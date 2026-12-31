using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.Gameplay;
using Spork.Menu;
using Spork.ModernWarStage;
using Spork.TribeStage;
using Spork.UI;
using Spork.WarStage;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Spork.SpaceStage
{
    /// Sets up and runs the space stage (specs/space-stage.md). By now: flying your great ship from star to star, and landing on their planets.
    public class SpaceStageGame : MonoBehaviour
    {
        [Header("Shared with the other stages")]
        public Material partMaterial;
        public Material glowMaterial;
        public Material skinMaterial;

        public const string SceneName = StageHandoff.SpaceScene;
        /// Typing this in the tribe, war or modern war stage shows this stage at once and saves nothing (for testing).
        public const string Code = "space";
        /// So near (of its radius) you have seen a planet; and from here its ground is close.
        public const float SeenFrom = 1.1f;
        /// How far the mouse turns the ship, and the look.
        const float MouseSteer = 0.021f, MouseLook = 0.13f;

        public SaveData data;
        public SpaceSave space;
        public Camera cam;
        public StarSystem system;
        public readonly ShipFlight flight = new ShipFlight();
        public ShipView view;
        public VehicleBody ship;
        public Cockpit cockpit;
        public SpaceHud hud;
        public PausePanel pause;
        public StarMap map;
        public FindsBook book;
        public Leap leap;
        public Stars stars;
        public readonly AutoSave autoSave = new AutoSave();
        /// The planet you are landing on, walking on or leaving (null: you fly).
        public Visit visit;
        /// Only to look at: nothing is saved.
        public bool trial;
        /// How whole the ship is. The shield mends itself; the hull only on the ground, or among friends.
        public float shield = 1f, hull = 1f;
        /// Who lives out there, their ships round this star, and whom you talk with.
        public Peoples peoples;
        public Skies skies;
        public Talk talk;
        public SpaceSounds sounds;
        public TalkPanel panel;
        /// What you make of the worlds, the panel for it (T), and the harbor (H) with the place where your ship's looks are changed.
        public Worlds worlds;
        /// Whoever comes for your towns.
        public Raids raids;
        /// What covers world after world, and its strands in space.
        public Smother smother;
        public SmotherSights strands;
        public WakePanel wake;
        public HarborPanel harbor;
        public ShipYardStage yard;

        Finish finish;
        Material sky;
        Transform dust;
        Vector3 middle;
        /// What the mouse has asked for, and how long that still turns the ship.
        Vector2 stick;
        float clock, shadowsBefore = -1f;
        static readonly int TravelId = Shader.PropertyToID("_SporkTravel"), WayId = Shader.PropertyToID("_SporkWay"), SunToId = Shader.PropertyToID("_SporkSunTo"), LandId = Shader.PropertyToID("_SporkLand");
        const float DustBox = 300f;

        public bool Paused => pause != null && pause.IsOpen;
        /// Your own world and its moon (null at any other star).
        public PlanetPlan Home => system.star.planets.Find(p => p.home);
        public PlanetPlan Moon => Home != null ? system.star.planets.Find(p => p.moonOf == Home.index) : null;
        /// Something lies over the picture that needs the mouse.
        public bool Busy => map != null && map.IsOpen || book != null && book.IsOpen || harbor != null && harbor.IsOpen || yard != null && yard.IsOpen;
        /// The star the course is set for (null: none).
        public Star Course => space.course > 0 && space.course - 1 != space.star && space.course <= Stars.Many ? stars.all[space.course - 1] : null;

        void Start()
        {
            var saved = SaveGame.TakePending(SceneName);
            var (from, only) = StageHandoff.TakeSpace();
            if (saved != null) Begin(saved, false);
            else Begin(from ?? WarStageGame.OnItsOwn(Spork.CreatureStage.Island.UseNew()), from == null || only);
        }

        public void Begin(SaveData d, bool onlyLook)
        {
            data = d;
            trial = onlyLook;
            if (data.creature == null || data.creature.sections.Count == 0) data.creature = CreatureDesign.Starter();
            bool first = data.space == null || !data.space.Begun;
            data.space = space = SpaceSave.Of(data);
            data.stage = SceneName;
            stars = Stars.Of(space.seed);
            peoples = new Peoples(stars, space.own);
            worlds = new Worlds(this);
            worlds.Begin();
            raids = new Raids(this);
            smother = new Smother(this);
            smother.Begin();
            CellAssets.part = partMaterial;
            CellAssets.glow = glowMaterial;
            CreatureSkins.template = skinMaterial;
            cam = Camera.main;
            // (What is being pictured is not for these eyes.)
            cam.cullingMask &= ~(1 << Photos.Layer);
            var sunlight = GameObject.Find("Sun").GetComponent<Light>();
            if (Application.isPlaying) Visit.Ready(cam);
            system = StarSystem.Make(Open(space.star), sunlight);
            Sky();
            finish = Finish.On(cam, Finish.Kind.Space);
            shadowsBefore = TribeStageGame.SetShadows(110f);

            ship = new GameObject("Your ship").AddComponent<VehicleBody>();
            ship.Build(space.ship);
            // (It turns round its own middle.)
            Refit();
            if (first || space.at == Vector3.zero) Launch(); else Back();
            leap = Leap.Make(this);
            view = cam.gameObject.AddComponent<ShipView>();
            view.Init(cam, flight, Mathf.Max(ship.Size.z * 2f, ship.Size.x * 1.5f, ship.Size.y));
            cockpit = Cockpit.Make(transform, space.ship, data.creature);
            cockpit.gameObject.SetActive(false);
            dust = Dust();
            talk = new Talk(this);
            strands = SmotherSights.Make(this);
            skies = Skies.Make(this);
            sounds = SpaceSounds.Make(this);
            hud = new GameObject("Space HUD").AddComponent<SpaceHud>();
            hud.Build(this);
            pause = new GameObject("Pause").AddComponent<PausePanel>();
            pause.Build();
            pause.saveButton.interactable = !trial;
            pause.onSave = Save;
            pause.AddMore("Your world", () => !trial && data.modern != null && data.modern.version > 0, GoHome);
            map = new GameObject("Star map").AddComponent<StarMap>();
            map.Build(this);
            book = new GameObject("Book of finds").AddComponent<FindsBook>();
            book.Build(this);
            panel = new GameObject("Talk").AddComponent<TalkPanel>();
            panel.Build(this);
            wake = new GameObject("Waking").AddComponent<WakePanel>();
            wake.Build(this);
            harbor = new GameObject("Harbor").AddComponent<HarborPanel>();
            harbor.Build(this);
            skies.Arrive();
            if (trial) hud.events.Add("Only to look at: nothing is saved here.", 12f);
            if (trial && Keyboard.current != null) Keyboard.current.onTextInput += Typed;
            Step(0f);
        }

        /// Typing this when you are only looking (see Code) brings shells, to try things out. In a real game it does nothing.
        public const string GoldCode = "gold";
        /// And this one brings pirates to a town of yours in half a minute.
        public const string RaidCode = "raid";
        /// And this one lets the Smother take the nearest world.
        public const string FeltCode = "felt";
        /// And this one brings its heart there, ready for the last fight.
        public const string BossCode = "boss";
        /// And these bring one of its two guards there.
        public const string HeadsCode = "heads", SpiderCode = "spider";
        string typed = "";
        public void Typed(char ch)
        {
            typed = (typed + char.ToLower(ch)).Substring(Mathf.Max(0, typed.Length - 7));
            if (trial && typed.EndsWith(RaidCode)) { typed = ""; raids.Try(); return; }
            if (trial && typed.EndsWith(BossCode))
            {
                typed = "";
                var h = visit == null ? smother.TryBoss() : null;
                hud.events.Add(h != null ? $"The heart of the Smother is on <b>{worlds.Plan(h.key).name}</b> now, and its roots are burnt." : "There is no world for its heart here.", 8f);
                skies.Again();
                return;
            }
            if (trial && (typed.EndsWith(HeadsCode) || typed.EndsWith(SpiderCode)))
            {
                int kind = typed.EndsWith(HeadsCode) ? Smother.ManyHeads : Smother.Spider;
                typed = "";
                var h = visit == null ? smother.TryGuard(kind) : null;
                string name = Smother.GuardName(kind);
                hud.events.Add(h != null ? $"{char.ToUpper(name[0]) + name.Substring(1)} {(kind == Smother.ManyHeads ? "wait" : "waits")} on <b>{worlds.Plan(h.key).name}</b> now." : "There is no world for it here.", 8f);
                skies.Again();
                return;
            }
            if (trial && typed.EndsWith(FeltCode))
            {
                typed = "";
                var h = visit == null ? smother.Try() : null;
                hud.events.Add(h != null ? $"The Smother has taken <b>{worlds.Plan(h.key).name}</b>." : "There is nothing for it to take here.", 8f);
                skies.Again();
                return;
            }
            if (!trial || !typed.EndsWith(GoldCode)) return;
            typed = "";
            space.shells += 5000f;
            hud.events.Add("5,000 shells, to try things out.", 6f);
        }

        /// How it flies, with this body and this engine.
        public void Refit()
        {
            middle = Vector3.up * (space.ship.Built ? ship.Size.y * 0.5f : ship.shape.ride * ship.Scale);
            flight.Use(space.ship);
            flight.quick *= Harbor.Quick(space);
        }

        /// Your ship looks like this from now on.
        public void Rebuild(Design d)
        {
            space.ship = d;
            ship.Build(d);
            Refit();
            var (inside, far) = (view.wantInside, view.want / view.len);
            view.Init(cam, flight, Mathf.Max(ship.Size.z * 2f, ship.Size.x * 1.5f, ship.Size.y));
            view.want = Mathf.Clamp(view.len * far, view.Least, view.Most);
            view.wantInside = inside;
            view.Snap();
            CellAssets.Kill(cockpit.gameObject);
            cockpit = Cockpit.Make(transform, d, data.creature);
            cockpit.gameObject.SetActive(false);
        }

        /// The harbor you are at (null: none). Over your own world or a world with a town of yours, or in such a town.
        public PlanetPlan HarborHere
        {
            get
            {
                if (leap.On || talk.On || skies.tow > 0f) return null;
                if (visit != null)
                {
                    var t = visit.part == Visit.Part.Walk && !visit.Renewing ? visit.explore.town : null;
                    // (Nobody trades while there is shooting.)
                    if (t == null || !t.Yours || visit.explore.faint > 0f || raids.OnFoot || visit.explore.plan.felt >= (int)Smother.Grown.Blanket) return null;
                    var d = visit.player.transform.position - t.middle;
                    return d.x * d.x + d.z * d.z < 40f * 40f ? visit.plan : null;
                }
                var p = Landable;
                return p != null && (p.home || p.houses > 0 && p.felt < (int)Smother.Grown.Blanket) && !(skies.fighting && skies.Foes > 0) ? p : null;
            }
        }

        /// Over the curve of your own world, where the ending of the modern war left it: the sun stands before you.
        void Launch()
        {
            var home = Home;
            if (home == null) { BeforeAWorld(); return; }
            var sun = -home.at.normalized;
            // (It is morning down there: the sun is just up over the edge of the world.)
            var side = Vector3.Cross(Vector3.up, sun).normalized;
            var up = (sun * 0.13f + side * 0.35f + Vector3.up * 0.93f).normalized;
            flight.at = home.at + up * (home.radius + 85f);
            var ahead = Vector3.ProjectOnPlane(sun * 0.95f - side * 0.3f, up).normalized;
            flight.turn = Quaternion.LookRotation((ahead - up * 0.07f).normalized, up);
            flight.throttle = 0.35f;
            flight.speed = ShipFlight.Cruise * flight.quick * flight.throttle;
        }

        /// This star with its planets, as you know them.
        Star Open(int id)
        {
            var s = stars.Open(id);
            foreach (var p in s.planets) p.name = space.NameOf(p);
            return s;
        }

        /// Where you were when the game was saved.
        void Back()
        {
            flight.at = space.at;
            // (Never in the ground.)
            var (near, far) = system.Nearest(flight.at);
            if (far < near.gap + 20f) flight.at = near.at + (flight.at - near.at).normalized * (near.radius + near.gap + 60f);
            var up = near.plan != null && far < near.radius ? (flight.at - near.at).normalized : Vector3.up;
            var way = space.way.sqrMagnitude > 0.5f ? space.way.normalized : Vector3.forward;
            flight.turn = Quaternion.LookRotation(way, Mathf.Abs(Vector3.Dot(way, up)) > 0.98f ? Vector3.right : up);
            flight.throttle = 0.4f;
            flight.speed = ShipFlight.Cruise * flight.quick * flight.throttle;
        }

        // ---------- To another star ----------

        /// (While all is hidden.) The old star is put away, and the other one stands there.
        public void ArriveAt(int id)
        {
            var sun = system.sunlight;
            CellAssets.Kill(system.gameObject);
            space.star = id;
            space.course = 0;
            if (!space.stars.Contains(id)) space.stars.Add(id);
            system = StarSystem.Make(Open(id), sun);
            BeforeAWorld();
            Sky();
            finish.sky.Whole();
            hud.Changed();
            skies.Arrive();
        }

        /// Close over this world, with the sun on it (null: before the finest one here).
        public void Over(PlanetPlan p)
        {
            if (p == null) { BeforeAWorld(); view.Snap(); return; }
            var toSun = -p.at.normalized;
            var side = Vector3.Cross(toSun, Vector3.up).normalized;
            flight.at = p.at + (toSun * 0.8f + side * 0.5f + Vector3.up * 0.35f).normalized * (p.radius * 2.1f + 80f);
            flight.turn = Quaternion.LookRotation(p.at + side * p.radius * 0.7f + Vector3.up * p.radius * 0.6f - flight.at, Vector3.up);
            (flight.turning, flight.bank, flight.boosting, flight.throttle) = (Vector3.zero, 0f, 0f, 0.3f);
            flight.speed = ShipFlight.Cruise * flight.quick * flight.throttle;
            view.Snap();
        }

        /// Before this star's finest planet, with the sun on it.
        void BeforeAWorld()
        {
            PlanetPlan best = null;
            float most = -1f;
            foreach (var p in system.star.planets) { float v = p.Moon ? 0f : p.radius / 900f + (p.ringTo > 0f ? 1f : 0f) + p.life; if (v > most) (most, best) = (v, p); }
            var toSun = -best.at.normalized;
            var side = Vector3.Cross(toSun, Vector3.up).normalized;
            float far = best.radius * Mathf.Max(4.4f, best.ringTo * 2.1f);
            for (int i = 0; i < 12; i++)
            {
                float s = i % 2 == 0 ? 1f : -1f;
                flight.at = best.at + (toSun * (0.75f - i * 0.05f) + side * s * (0.7f + i * 0.05f) + Vector3.up * 0.24f).normalized * far;
                flight.turn = Quaternion.LookRotation(best.at + side * s * best.radius * 0.8f + Vector3.up * best.radius * 0.5f - flight.at, Vector3.up);
                bool free = true;
                foreach (var b in system.bodies) for (float d = 0f; d < 1700f; d += 100f) free &= (flight.at - flight.Forward * d - b.at).magnitude > b.radius + b.gap + 60f;
                if (free) break;
            }
            flight.throttle = 0.45f;
            flight.speed = ShipFlight.Cruise * flight.quick * flight.throttle;
        }

        /// Out of the light: the star lies before you.
        public void Arrived() { hud.Leapt(); Keep(); }

        void Sky()
        {
            if (sky != null) CellAssets.Kill(sky);
            sky = new Material(Sea.Look("SpaceSky")) { name = "sky", hideFlags = HideFlags.DontSave };
            var tint = Color.white * 0.42f;
            if (system.star.id != 0)
            {
                // Each star has its own part of the sky, in its own colors.
                var dice = new System.Random(system.star.seed + 5);
                float R(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
                float h = R(0f, 1f), other = Mathf.Repeat(h + R(0.12f, 0.45f) * (dice.Next(2) == 0 ? 1f : -1f), 1f);
                sky.SetColor("_Deep", Color.HSVToRGB(h, 0.6f, R(0.05f, 0.09f)));
                sky.SetColor("_One", Color.HSVToRGB(h, R(0.65f, 0.85f), R(0.42f, 0.6f)));
                sky.SetColor("_Two", Color.HSVToRGB(other, R(0.65f, 0.85f), R(0.36f, 0.55f)));
                sky.SetColor("_Three", Color.HSVToRGB(Mathf.Repeat(Mathf.LerpAngle(h * 360f, other * 360f, 0.5f) / 360f, 1f), 0.5f, 0.98f));
                sky.SetFloat("_Strength", R(0.55f, 1.35f));
                sky.SetVector("_Shift", new Vector4(R(1f, 30f), R(1f, 30f), R(1f, 30f), 0f));
                tint = Color.HSVToRGB(h, 0.25f, 0.5f);
            }
            RenderSettings.skybox = sky;
            cam.clearFlags = CameraClearFlags.Skybox;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            bool own = system.star.id == 0;
            RenderSettings.ambientSkyColor = own ? new Color(0.36f, 0.36f, 0.56f) : tint;
            RenderSettings.ambientEquatorColor = own ? new Color(0.4f, 0.32f, 0.5f) : tint * 0.85f;
            RenderSettings.ambientGroundColor = own ? new Color(0.5f, 0.36f, 0.54f) : tint * 1.05f;
            Shader.SetGlobalVector(LandId, Vector4.zero);
            Firelight.Dark();
        }

        Transform Dust()
        {
            const int count = 420;
            var mesh = MeshKit.CachedMesh("space dust", () =>
            {
                var rnd = new System.Random(4);
                float R() => (float)rnd.NextDouble();
                var v = new List<Vector3>();
                var at = new List<Vector4>();
                var tris = new List<int>();
                for (int i = 0; i < count; i++)
                {
                    int k = v.Count;
                    var p = new Vector4(R(), R(), R(), R());
                    foreach (var c in new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(0.5f, 0.5f), new Vector3(-0.5f, 0.5f) }) { v.Add(c); at.Add(p); }
                    tris.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                }
                var m = new Mesh();
                m.SetVertices(v);
                m.SetUVs(1, at);
                m.SetTriangles(tris, 0);
                m.bounds = new Bounds(Vector3.zero, Vector3.one * DustBox);
                return m;
            });
            var go = new GameObject("dust");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Sea.Look("SpaceDust");
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        // ---------- Saving ----------

        public bool Save()
        {
            if (trial || !AutoSave.On) return false;
            Gather();
            return SaveGame.Write(data);
        }

        /// Everything as it is now goes into the data.
        public void Gather()
        {
            if (visit != null) (space.at, space.way) = (visit.plan.at + visit.up * (visit.plan.radius + 160f), Vector3.ProjectOnPlane(flight.Forward, visit.up));
            else (space.at, space.way) = (flight.at, flight.Forward);
            data.stage = SceneName;
        }

        /// Something worth keeping has happened.
        public void Keep() { if (!trial && AutoSave.On) Save(); }

        /// Back to the modern war of this game.
        void GoHome()
        {
            Save();
            Gather();
            pause.Close();
            StageHandoff.StoreModern(data, false);
            MainMenu.Load(StageHandoff.ModernScene);
        }

        // ---------- Every frame ----------

        public void Step(float dt)
        {
            sounds.Step(dt);
            if (Paused) return;
            if (Busy) { if (yard != null && yard.IsOpen) yard.Step(dt); else if (harbor.IsOpen) harbor.Step(); else if (book.IsOpen) book.Step(); else map.Step(dt); return; }
            clock += dt;
            worlds.Step(dt);
            raids.Step(dt);
            smother.Step(dt);
            wake.Step(dt);
            if (wake.IsOpen && visit != null) visit.LetGo();
            if (leap.On) { leap.Step(dt); hud.Step(dt); return; }
            if (!trial) autoSave.Step(dt, Save);
            if (talk.On) { talk.Step(dt); if (visit != null) visit.LetGo(); }
            panel.Step(dt);
            if (visit != null)
            {
                visit.Step(dt);
                if (visit.part == Visit.Part.Done) { CellAssets.Kill(visit.gameObject); visit = null; skies.Again(); Keep(); }
                hud.Step(dt);
                return;
            }
            // (While you talk the ships drift on slowly.)
            float slow = talk.On ? 0.3f : 1f;
            if (talk.On || skies.tow > 0f) { flight.LetGo(); stick = Vector2.zero; }
            if (leap.Ask(dt) && leap.On) { hud.Step(dt); return; }
            // (The mouse asks for a turn, and the ship makes it.)
            flight.steer += stick;
            stick = Vector2.Lerp(stick, Vector2.zero, 1f - Mathf.Exp(-5f * dt));
            flight.Step(dt * slow, system);
            StepLook(dt * slow);
            skies.Step(dt * slow);
            space.at = flight.at;
            Seen();
            hud.Step(dt);
        }

        /// How the ship lies: a little into its turns.
        public Quaternion Deck => flight.turn * Quaternion.Euler(-flight.turning.y * 0.1f, flight.turning.x * 0.1f, flight.bank);

        public void StepLook(float dt)
        {
            var deck = Deck;
            cockpit.transform.SetPositionAndRotation(Vector3.zero, deck);
            view.Step(dt, deck, Vector3.zero, system);
            system.Step(dt, flight.at, cam);
            strands.Look();
            bool inside = view.Inside;
            if (cockpit.gameObject.activeSelf != inside) cockpit.gameObject.SetActive(inside);
            if (ship.gameObject.activeSelf == inside) ship.gameObject.SetActive(!inside);
            ship.transform.SetPositionAndRotation(-(deck * middle), deck);
            float cruise = flight.speed / (ShipFlight.Cruise * flight.quick);
            ship.Burn(inside ? 0f : Mathf.Clamp01(0.12f + 0.4f * Mathf.Min(1f, cruise) + 0.5f * flight.boosting), clock, dt, cam, 1f);
            if (inside) cockpit.Step(dt, flight, shield, hull);
            // Lamps and windows are lit out here.
            var to = -flight.at.normalized;
            Shader.SetGlobalVector(SunToId, new Vector4(to.x, to.y, to.z, 1f));
            var at = flight.at;
            Shader.SetGlobalVector(TravelId, new Vector4(Mathf.Repeat(at.x, DustBox), Mathf.Repeat(at.y, DustBox), Mathf.Repeat(at.z, DustBox), 0f));
            var way = flight.Forward * Mathf.Min(flight.speed * 0.021f, 26f);
            Shader.SetGlobalVector(WayId, new Vector4(way.x, way.y, way.z, Mathf.Clamp01(0.25f + flight.speed / 400f)));
        }

        /// The planets you have come near to.
        void Seen()
        {
            foreach (var p in system.star.planets)
                if ((flight.at - p.at).magnitude < p.radius * (1f + SeenFrom) + 60f)
                {
                    if (!space.seen.Contains(p.Key) && !p.home) { space.seen.Add(p.Key); hud.Found(p); }
                    if (space.wishes.Count > 0) Wishes.Look(this, p);
                }
        }

        // ---------- Those who live here ----------

        /// May you land there? (Those who live there may not want it yet.)
        public bool MayLand(PlanetPlan p) => p.people < 0 || p.felt > 0 || space.Welcome(peoples.Of(p));

        /// The ship you could talk to now with E (null: none, or E lands).
        public OtherShip Speaker
        {
            get
            {
                if (visit != null || leap.On || talk.On) return null;
                var s = skies.Near;
                if (s == null || s.who.number == Smother.SmombieNumber) return null;
                var p = Landable;
                return p == null || p.home || !MayLand(p) || !space.With(s.who).met ? s : null;
            }
        }

        // ---------- Landing ----------

        /// The planet or moon the ship is close enough to for landing (null: none).
        public PlanetPlan Landable
        {
            get
            {
                if (visit != null) return null;
                var (near, far) = system.Nearest(flight.at);
                return near.plan != null && far < near.plan.radius * 0.55f + 90f ? near.plan : null;
            }
        }

        /// E: down to the planet below. False where one can't land.
        public bool Land()
        {
            var p = Landable;
            if (p == null) return false;
            if (p.home) { hud.HomeLater(); return false; }
            if (!MayLand(p)) { hud.NotYet(peoples.Of(p)); return false; }
            if (skies.fighting && skies.Foes > 0) { hud.events.Add("Not while they are after you.", 5f); return false; }
            flight.LetGo();
            stick = Vector2.zero;
            view.looking = false;
            visit = Visit.Begin(this, p);
            return true;
        }

        public void DustShows(bool on) => dust.gameObject.SetActive(on);

        /// Space is put away while you are on a planet's ground, and comes back afterward.
        public void Away(bool away)
        {
            system.gameObject.SetActive(!away);
            skies.gameObject.SetActive(!away);
            dust.gameObject.SetActive(!away);
            cockpit.gameObject.SetActive(false);
            if (away) { CellAssets.Kill(finish.gameObject); Shader.SetGlobalVector(SunToId, Vector4.zero); return; }
            Sky();
            system.sunlight.shadowStrength = 0.85f;
            finish = Finish.On(cam, Finish.Kind.Space);
            TribeStageGame.SetShadows(110f);
        }

        /// Over the planet you just left, flying on.
        public void Lift(PlanetPlan p, Vector3 up)
        {
            flight.at = p.at + up * (p.radius + Mathf.Max(90f, p.radius * 0.16f));
            var along = Vector3.ProjectOnPlane(p.at.normalized, up);
            if (along.sqrMagnitude < 0.05f) along = Vector3.ProjectOnPlane(Vector3.up, up);
            flight.turn = Quaternion.LookRotation((along.normalized + up * 0.45f).normalized, up);
            (flight.turning, flight.bank, flight.boosting, flight.throttle) = (Vector3.zero, 0f, 0f, 0.6f);
            flight.speed = ShipFlight.Cruise * flight.quick * flight.throttle;
        }

        // ---------- Keys and mouse ----------

        void ReadInput()
        {
            flight.LetGo();
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && kb.bKey.wasPressedThisFrame && !leap.On && (visit == null || visit.part == Visit.Part.Walk)) { visit?.LetGo(); book.Open(); return; }
            if (kb != null && kb.hKey.wasPressedThisFrame && HarborHere != null) { visit?.LetGo(); harbor.Open(); return; }
            if (visit != null)
            {
                if (kb != null && kb.tKey.wasPressedThisFrame && WakePanel.May(this)) { visit.LetGo(); wake.Open(); return; }
                visit.ReadInput();
                return;
            }
            if (kb != null)
            {
                var digits = new[] { kb.digit1Key, kb.digit2Key, kb.digit3Key, kb.digit4Key };
                for (int i = 0; i < digits.Length; i++) if (digits[i].wasPressedThisFrame && !leap.On) skies.Take(i);
                if (kb.eKey.wasPressedThisFrame && skies.tow <= 0f)
                {
                    if (Speaker is OtherShip s) { talk.Open(s.who, false); return; }
                    if (Land()) return;
                }
                if (kb.mKey.wasPressedThisFrame && !leap.On) { map.Open(); return; }
                float K(bool more, bool less) => (more ? 1f : 0f) - (less ? 1f : 0f);
                flight.gas = K(kb.wKey.isPressed, kb.sKey.isPressed);
                flight.steer = new Vector2(K(kb.dKey.isPressed || kb.rightArrowKey.isPressed, kb.aKey.isPressed || kb.leftArrowKey.isPressed), K(kb.upArrowKey.isPressed, kb.downArrowKey.isPressed));
                flight.roll = K(kb.eKey.isPressed, kb.qKey.isPressed);
                flight.boost = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            }
            view.looking = false;
            skies.held = false;
            if (mouse == null || Cursor.lockState != CursorLockMode.Locked) return;
            view.looking = mouse.rightButton.isPressed;
            skies.held = mouse.leftButton.isPressed && !leap.On;
            var by = mouse.delta.ReadValue();
            if (view.looking) view.Look(by * MouseLook); else Mouse_(by);
            float scroll = mouse.scroll.ReadValue().y;
            // (One click of the wheel is 120 with some mice, 1 with others.)
            if (Mathf.Abs(scroll) > 0.01f) view.Zoom(Mathf.Abs(scroll) >= 20f ? scroll / 120f : Mathf.Sign(scroll));
        }

        /// The mouse was moved by so many dots.
        public void Mouse_(Vector2 by) => stick = Vector2.ClampMagnitude(stick + by * MouseSteer, 1f);

        public void Escape() { if (yard != null && yard.IsOpen) yard.Close(); else if (harbor.IsOpen) harbor.Close(); else if (wake.IsOpen && !Paused) wake.Close(); else if (talk.On && !Paused) talk.Leave(); else if (book.IsOpen) book.Close(); else if (Busy) map.Escape(); else if (Paused) pause.Escape(); else pause.Open(); }

        void OnApplicationFocus(bool on) { if (!on) visit?.LetGo(); }

        void Update()
        {
            if (view == null) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Escape();
            bool hold = !Paused && !Busy && !talk.On && !wake.IsOpen && Application.isFocused;
            Cursor.lockState = hold ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !hold;
            if (book.IsOpen) { if (Keyboard.current != null && Keyboard.current.bKey.wasPressedThisFrame) book.Close(); }
            else if (harbor.IsOpen) harbor.ReadInput();
            else if (yard != null && yard.IsOpen) { }
            else if (Busy) { if (!Paused) map.ReadInput(); }
            else if (wake.IsOpen) { if (!Paused) wake.ReadInput(); }
            else if (talk.On) { if (!Paused) panel.ReadInput(); }
            else if (!Paused) ReadInput();
            // (After a hitch nothing makes a big jump.)
            Step(Mathf.Min(Time.deltaTime, 0.1f));
        }

        void OnDestroy()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput -= Typed;
            if (sky != null) CellAssets.Kill(sky);
            if (shadowsBefore > 0f) TribeStageGame.SetShadows(shadowsBefore);
            Shader.SetGlobalVector(SunToId, Vector4.zero);
            Firelight.Dark();
            MainMenu.FreeMouse();
        }
    }
}

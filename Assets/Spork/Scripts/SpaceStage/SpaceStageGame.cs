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
    /// Sets up and runs the space stage (specs/space-stage.md). By now: flying your great ship through your own sun's planets, and landing on them.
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
        /// The planet you are landing on, walking on or leaving (null: you fly).
        public Visit visit;
        /// Only to look at: nothing is saved.
        public bool trial;
        /// How whole the ship is. (Nothing can hurt it yet.)
        public float shield = 1f, hull = 1f;

        Finish finish;
        Transform dust;
        Vector3 middle;
        /// What the mouse has asked for, and how long that still turns the ship.
        Vector2 stick;
        float clock, shadowsBefore = -1f;
        static readonly int TravelId = Shader.PropertyToID("_SporkTravel"), WayId = Shader.PropertyToID("_SporkWay"), SunToId = Shader.PropertyToID("_SporkSunTo"), LandId = Shader.PropertyToID("_SporkLand");
        const float DustBox = 300f;

        public bool Paused => pause != null && pause.IsOpen;
        public PlanetPlan Home => system.star.planets[0];
        public PlanetPlan Moon => system.star.planets[1];

        void Start()
        {
            var (from, only) = StageHandoff.TakeSpace();
            Begin(from ?? WarStageGame.OnItsOwn(Spork.CreatureStage.Island.UseNew()), from == null || only);
        }

        public void Begin(SaveData d, bool onlyLook)
        {
            data = d;
            trial = onlyLook;
            if (data.creature == null || data.creature.sections.Count == 0) data.creature = CreatureDesign.Starter();
            space = SpaceSave.Of(data);
            CellAssets.part = partMaterial;
            CellAssets.glow = glowMaterial;
            CreatureSkins.template = skinMaterial;
            cam = Camera.main;
            var sunlight = GameObject.Find("Sun").GetComponent<Light>();
            if (Application.isPlaying) Visit.Ready(cam);
            Sky();
            system = StarSystem.Make(Star.Home(space.seed, "Your world"), sunlight);
            finish = Finish.On(cam, Finish.Kind.Space);
            shadowsBefore = TribeStageGame.SetShadows(110f);

            ship = new GameObject("Your ship").AddComponent<VehicleBody>();
            ship.Build(space.ship);
            // (It turns round its own middle.)
            middle = Vector3.up * (space.ship.Built ? ship.Size.y * 0.5f : ship.shape.ride * ship.Scale);
            flight.Use(space.ship);
            Launch();
            view = cam.gameObject.AddComponent<ShipView>();
            view.Init(cam, flight, Mathf.Max(ship.Size.z * 2f, ship.Size.x * 1.5f, ship.Size.y));
            cockpit = Cockpit.Make(transform, space.ship, data.creature);
            cockpit.gameObject.SetActive(false);
            dust = Dust();

            hud = new GameObject("Space HUD").AddComponent<SpaceHud>();
            hud.Build(this);
            pause = new GameObject("Pause").AddComponent<PausePanel>();
            pause.Build();
            pause.saveButton.interactable = !trial;
            pause.onSave = () => false;
            if (trial) hud.events.Add("Only to look at: nothing is saved here.", 12f);
            Step(0f);
        }

        /// Over the curve of your own world, where the ending of the modern war left it: the sun stands before you.
        void Launch()
        {
            var home = Home;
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

        void Sky()
        {
            RenderSettings.skybox = Sea.Look("SpaceSky");
            cam.clearFlags = CameraClearFlags.Skybox;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.36f, 0.36f, 0.56f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.32f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.5f, 0.36f, 0.54f);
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

        // ---------- Every frame ----------

        public void Step(float dt)
        {
            if (Paused) return;
            clock += dt;
            if (visit != null)
            {
                visit.Step(dt);
                if (visit.part == Visit.Part.Done) { CellAssets.Kill(visit.gameObject); visit = null; }
                hud.Step(dt);
                return;
            }
            // (The mouse asks for a turn, and the ship makes it.)
            flight.steer += stick;
            stick = Vector2.Lerp(stick, Vector2.zero, 1f - Mathf.Exp(-5f * dt));
            flight.Step(dt, system);
            space.at = flight.at;
            StepLook(dt);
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
                if (!space.seen.Contains(p.index) && !p.home && (flight.at - p.at).magnitude < p.radius * (1f + SeenFrom) + 60f) { space.seen.Add(p.index); hud.Found(p); }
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
            flight.LetGo();
            stick = Vector2.zero;
            view.looking = false;
            visit = Visit.Begin(this, p);
            return true;
        }

        /// Space is put away while you are on a planet's ground, and comes back afterward.
        public void Away(bool away)
        {
            system.gameObject.SetActive(!away);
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
            if (visit != null) { visit.ReadInput(); return; }
            if (kb != null)
            {
                if (kb.eKey.wasPressedThisFrame && Land()) return;
                float K(bool more, bool less) => (more ? 1f : 0f) - (less ? 1f : 0f);
                flight.gas = K(kb.wKey.isPressed, kb.sKey.isPressed);
                flight.steer = new Vector2(K(kb.dKey.isPressed || kb.rightArrowKey.isPressed, kb.aKey.isPressed || kb.leftArrowKey.isPressed), K(kb.upArrowKey.isPressed, kb.downArrowKey.isPressed));
                flight.roll = K(kb.eKey.isPressed, kb.qKey.isPressed);
                flight.boost = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            }
            view.looking = false;
            if (mouse == null || Cursor.lockState != CursorLockMode.Locked) return;
            view.looking = mouse.rightButton.isPressed;
            var by = mouse.delta.ReadValue();
            if (view.looking) view.Look(by * MouseLook); else Mouse_(by);
            float scroll = mouse.scroll.ReadValue().y;
            // (One click of the wheel is 120 with some mice, 1 with others.)
            if (Mathf.Abs(scroll) > 0.01f) view.Zoom(Mathf.Abs(scroll) >= 20f ? scroll / 120f : Mathf.Sign(scroll));
        }

        /// The mouse was moved by so many dots.
        public void Mouse_(Vector2 by) => stick = Vector2.ClampMagnitude(stick + by * MouseSteer, 1f);

        public void Escape() { if (Paused) pause.Escape(); else pause.Open(); }

        void OnApplicationFocus(bool on) { if (!on) visit?.LetGo(); }

        void Update()
        {
            if (view == null) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Escape();
            bool hold = !Paused && Application.isFocused;
            Cursor.lockState = hold ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !hold;
            if (!Paused) ReadInput();
            // (After a hitch nothing makes a big jump.)
            Step(Mathf.Min(Time.deltaTime, 0.1f));
        }

        void OnDestroy()
        {
            if (shadowsBefore > 0f) TribeStageGame.SetShadows(shadowsBefore);
            Shader.SetGlobalVector(SunToId, Vector4.zero);
            Firelight.Dark();
            MainMenu.FreeMouse();
        }
    }
}

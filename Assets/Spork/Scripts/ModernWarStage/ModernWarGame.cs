using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.Menu;
using Spork.TribeStage;
using Spork.UI;
using Spork.WarStage;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spork.ModernWarStage
{
    /// Sets up and runs the modern war stage: seven islands in one sea, seen from above. You build your city; the other cities and all
    /// vehicles are only pretended yet, and the rest is added piece by piece (specs/modern-war-stage.md).
    public class ModernWarGame : MonoBehaviour
    {
        [Header("Shared with the other stages")]
        public Material partMaterial;
        public Material glowMaterial;
        public Material skinMaterial;
        public Material waterMaterial;
        public Material groundMaterial;

        public const string SceneName = StageHandoff.ModernScene;
        /// Typing this in the tribe or war stage shows this stage at once and saves nothing (for testing).
        public const string Code = "modern";

        public SaveData data;
        public Camera cam;
        public SeaWorld world;
        public PretendWorld pretend;
        public SeaCamera view;
        public DayCycle day;
        public LandLook look;
        public ModernHud hud;
        public SeaMap map;
        public PausePanel pause;
        public City city;
        public Townsfolk folk;
        public CityTools tools;
        public CitySounds sounds;
        public readonly AutoSave autoSave = new AutoSave();
        /// Only to look at: nothing is saved.
        public bool trial;
        Gameplay.Finish finish;
        IslandCopy over;
        float shadowsBefore = -1f;

        /// For the checks: all the free places have a city, too.
        public static bool full;

        public bool Paused => pause != null && pause.IsOpen;
        public Color Colour => TribeColours.All[Mathf.Clamp(data.war != null && data.war.version > 0 ? data.war.colour : 0, 0, TribeColours.All.Length - 1)];
        public Vector3 Home => world.Yours.nest;
        /// The shells you have. (Parts of one count, too, but aren't shown.)
        public float Shells { get => data.modern.shells; set => data.modern.shells = value; }

        void Start()
        {
            var saved = SaveGame.TakePending(SceneName);
            var (from, look_) = StageHandoff.TakeModern();
            if (saved != null) Begin(saved, false);
            else Begin(from ?? WarStageGame.OnItsOwn(Island.UseNew()), from != null && look_);
        }

        public void Begin(SaveData d, bool onlyLook)
        {
            data = d;
            trial = onlyLook;
            if (data.creature == null || data.creature.sections.Count == 0) data.creature = CreatureDesign.Starter();
            bool first = data.modern == null || data.modern.version == 0 || data.modern.cities.Count == 0;
            if (first) data.modern = ModernSave.Of(data);
            var plan = SeaPlan.For(data.map);
            SeaMap.Draw(plan);
            UiKit.tribe = this;
            CellAssets.part = partMaterial;
            CellAssets.glow = glowMaterial;
            CreatureSkins.template = skinMaterial;
            cam = Camera.main;
            CreatureStageGame.Atmosphere(cam);
            // (Hazy by how far each spot of the water is, for the sheet is as wide as the sea.)
            waterMaterial = new Material(waterMaterial) { hideFlags = HideFlags.DontSave };
            waterMaterial.SetFloat("_TrueFog", 1f);
            world = SeaWorld.Make(plan, partMaterial, waterMaterial, groundMaterial);
            if (first) data.modern.cities.Add(new City.Save { name = CityName, at = Home - world.Yours.at });
            city = City.Make(world, data.modern.cities[0], Colour);
            if (full) city.Fill(new System.Random(data.map));
            pretend = PretendWorld.Fill(world, Colour, full, city.name);
            tools = new CityTools(this);
            view = cam.gameObject.AddComponent<SeaCamera>();
            view.Init(cam, world, Home);
            if (!first && data.modern.distance > 0f) { view.LookAt(data.modern.focus, data.modern.distance); view.wantYaw = data.modern.yaw; view.Snap(); }
            day = new GameObject("Day").AddComponent<DayCycle>();
            day.Init(cam, glowMaterial);
            day.top = world.Top;
            // (So that the windows and lanterns of the city tell.)
            day.deep = 0.2f;
            if (!first) { day.time = data.modern.time; day.Apply(); }
            finish = Gameplay.Finish.On(cam, Gameplay.Finish.Kind.Land);
            look = LandLook.Make(cam, world.Yours.root.GetComponent<Island>());
            look.ground = world.Height;
            look.PlantFlowers();
            folk = Townsfolk.Make(city, data.creature, world.Height);
            sounds = new GameObject("City sounds").AddComponent<CitySounds>();
            sounds.Init(cam);
            city.onPart = Part;
            shadowsBefore = TribeStageGame.SetShadows(150f);
            hud = new GameObject("Modern HUD").AddComponent<ModernHud>();
            hud.Build(this);
            map = new GameObject("Sea map").AddComponent<SeaMap>();
            map.Build(this);
            pause = new GameObject("Pause").AddComponent<PausePanel>();
            pause.Build();
            pause.saveButton.interactable = !trial;
            pause.onSave = Save;
            Greet(first);
            Step(0f);
        }

        string CityName => string.IsNullOrWhiteSpace(data.creature.name) ? "Your city" : "City of the " + data.creature.name;

        /// The first few things to do, one after the other.
        void Greet(bool first)
        {
            if (trial) hud.events.Add("Only to look at: nothing is saved here.", 14f);
            if (city.streets.all.Count > 0) return;
            if (first) hud.events.Add("Move with <b>W A S D</b>, turn with <b>Q</b> and <b>E</b>. Turn the mouse wheel to go far out, until you see the whole sea.", 24f);
            hud.events.Add("Many years later your village is a city. Press <b>Street</b> at the bottom, and pull a street out of the square.", 40f);
        }

        // ---------- Building ----------

        /// A street was laid.
        public void Laid(Streets.Street s)
        {
            sounds.Begin(s.way[s.way.Length / 2]);
            for (int i = 0; i < s.way.Length; i += 3) look.Land(s.way[i], 1.1f, 5f);
            if (city.streets.all.Count == 1 && city.Count(CityKind.Home) == 0) hud.events.Add("Now press <b>Buildings</b>, and put a home beside your street.", 30f);
            autoSave.Soon();
        }

        /// A building was begun.
        public void Placed(City.Building b)
        {
            sounds.Begin(b.at);
            look.Land(b.at, b.Info.radius * 0.8f, 8f);
            if (b.kind == CityKind.Home && city.Count(CityKind.Home) == 1 && city.Count(CityKind.Workshop) == 0)
                hud.events.Add("A <b>Workshop</b> makes shells, and more with homes near it. But nobody likes one right next door.", 30f);
            else if (b.kind == CityKind.Workshop && city.Count(CityKind.Workshop) == 1)
                hud.events.Add("Workshops are noisy. A <b>Joy place</b> makes people content again. Point at your city's name to see how they feel.", 30f);
            autoSave.Soon();
        }

        /// Something was taken away there.
        public void Gone(Vector3 at, float wide)
        {
            sounds.Done(at);
            look.Land(at, wide, 10f);
            autoSave.Soon();
        }

        /// Another part of a building stands, or all of it.
        void Part(City.Building b, bool done)
        {
            look.Land(b.at + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * b.Info.radius * 0.8f, 1f, 4f);
            if (!done) { sounds.Part(b.at); return; }
            sounds.Done(b.at);
            autoSave.Soon();
        }

        /// The land, the flag and the people learn of what was changed.
        void Tell()
        {
            city.changed = false;
            city.Plant();
            look.WearNone();
            city.Wear(look);
            look.WearDone();
            folk.Lost();
            pretend.cities[0].flag.position = city.FlagAt;
        }

        // ---------- Saving ----------

        public bool Save()
        {
            if (trial || !AutoSave.On) return false;
            var m = data.modern;
            (m.time, m.focus, m.yaw, m.distance) = (day.time, view.wantFocus, Mathf.Repeat(view.wantYaw, 360f), view.wantDistance);
            m.cities[0] = city.ToSave();
            data.stage = SceneName;
            return SaveGame.Write(data);
        }

        // ---------- Every frame ----------

        public void Step(float dt)
        {
            hud.Step(dt);
            map.Step();
            if (Paused) return;
            Shells += city.Live(dt, DayCycle.DayLength);
            if (city.changed) Tell();
            view.Step(dt);
            day.Step(dt, view.focus);
            pretend.Step(dt, cam, view.distance);
            sounds.Step(dt);
            autoSave.Step(dt, Save);
            StepLook(dt);
        }

        /// The view was put somewhere at once (for the checks and pictures).
        public void LookAt(Vector3 at, float distance, float yaw = 0f)
        {
            view.LookAt(at, distance);
            view.wantYaw = yaw;
            view.Snap();
            Step(0f);
        }

        void StepLook(float dt)
        {
            var eye = cam.transform.position;
            world.Show(eye);
            // The leaves and the thick grass belong to the island you are over.
            var here = world.Nearest(view.focus);
            if (here != over) look.leaves.Of((over = here).crowns);
            pretend.Tidy(look, view.focus);
            city.Step(dt, day.Night, look, view.focus);
            folk.Step(dt, eye);
            look.Step(dt, view.focus, LandLook.GrassFrom(view.distance));
            TribeStageGame.SetShadows(Mathf.Clamp(view.distance * 1.5f, 150f, 520f));
            // The haze over the land is for looking along it: from high up there is less and less of it.
            if (finish != null) finish.sky.air = new Vector4(Mathf.Lerp(0.68f, 0.3f, view.Far), Mathf.Lerp(150f, 1500f, view.Far), Mathf.Lerp(34f, 60f, view.Far), 0f);
        }

        // ---------- Keys and mouse ----------

        public void HomeKey() => view.LookAt(Home, SeaCamera.CityDistance);

        float dragged;

        void ReadInput(float dt)
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var way = Vector2.zero;
            if (kb != null)
            {
                if (kb.mKey.wasPressedThisFrame) { if (map.IsOpen) map.Close(); else { tools.Cancel(); hud.bar.CloseCards(); map.Open(); } }
                if (kb.hKey.wasPressedThisFrame) { map.Close(); HomeKey(); }
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) way.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) way.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) way.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) way.x -= 1f;
                if (kb.qKey.isPressed) view.Turn(SeaCamera.TurnRate * dt);
                if (kb.eKey.isPressed) view.Turn(-SeaCamera.TurnRate * dt);
            }
            if (map.IsOpen) return;
            if (mouse != null && Application.isFocused)
            {
                bool overUi = UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
                bool turning = mouse.middleButton.isPressed || mouse.rightButton.isPressed;
                var at = mouse.position.ReadValue();
                var ray = cam.ScreenPointToRay(at);
                tools.Point(!overUi && world.Under(ray, out var there) ? there : (Vector3?)null, ray);
                if (mouse.leftButton.wasPressedThisFrame && !overUi) { hud.bar.CloseCards(); tools.Press(); }
                if (mouse.leftButton.wasReleasedThisFrame) tools.Release();
                // (The right button turns the view; only clicked, it lets go of what is in the hand.)
                if (mouse.rightButton.wasPressedThisFrame) dragged = 0f;
                if (turning) dragged += mouse.delta.ReadValue().magnitude;
                if (mouse.rightButton.wasReleasedThisFrame && dragged < 6f) { tools.Cancel(); hud.bar.CloseCards(); }
                if (turning) view.Turn(mouse.delta.ReadValue().x * SeaCamera.DragTurn);
                else way += TribeStageGame.EdgeWay(mouse.position.ReadValue(), new Vector2(Screen.width, Screen.height));
                float scroll = mouse.scroll.ReadValue().y;
                if (!overUi && Mathf.Abs(scroll) > 0.01f) view.Zoom(scroll, scroll > 0f && world.Under(cam.ScreenPointToRay(mouse.position.ReadValue()), out var under) ? under : (Vector3?)null);
            }
            view.Pan(Vector2.ClampMagnitude(way, 1f), dt);
        }

        public void Escape()
        {
            if (map.IsOpen) map.Close();
            else if (Paused) pause.Escape();
            else if (hud.bar.CardsOpen) hud.bar.CloseCards();
            else if (tools.tool != CityTools.Tool.None) tools.Cancel();
            else pause.Open();
        }

        void Update()
        {
            if (view == null) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Escape();
            if (!Paused) ReadInput(Time.deltaTime);
            // (After a hitch nothing makes a big jump.)
            Step(Mathf.Min(Time.deltaTime, 0.1f));
        }

        void OnDestroy()
        {
            if (shadowsBefore > 0f) TribeStageGame.SetShadows(shadowsBefore);
            if (waterMaterial != null && (waterMaterial.hideFlags & HideFlags.DontSaveInEditor) != 0) CellAssets.Kill(waterMaterial);
            MainMenu.FreeMouse();
        }
    }
}

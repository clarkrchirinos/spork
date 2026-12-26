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
    /// Sets up and runs the modern war stage: seven islands in one sea, seen from above. For now they are only to be looked at, with
    /// pretend cities and vehicles; the rest is added piece by piece (specs/modern-war-stage.md).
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
        Gameplay.Finish finish;
        IslandCopy over;
        float shadowsBefore = -1f;

        /// For the checks: all the free places have a city, too.
        public static bool full;

        public bool Paused => pause != null && pause.IsOpen;
        public Color Colour => TribeColours.All[Mathf.Clamp(data.war != null && data.war.version > 0 ? data.war.colour : 0, 0, TribeColours.All.Length - 1)];
        public Vector3 Home => world.Yours.nest;

        void Start()
        {
            var (from, _) = StageHandoff.TakeModern();
            Begin(from ?? WarStageGame.OnItsOwn(Island.UseNew()));
        }

        public void Begin(SaveData d)
        {
            data = d;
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
            pretend = PretendWorld.Fill(world, Colour, full);
            view = cam.gameObject.AddComponent<SeaCamera>();
            view.Init(cam, world, Home);
            day = new GameObject("Day").AddComponent<DayCycle>();
            day.Init(cam, glowMaterial);
            day.top = world.Top;
            finish = Gameplay.Finish.On(cam, Gameplay.Finish.Kind.Land);
            look = LandLook.Make(cam, world.Yours.root.GetComponent<Island>());
            look.ground = world.Height;
            look.PlantFlowers();
            shadowsBefore = TribeStageGame.SetShadows(150f);
            hud = new GameObject("Modern HUD").AddComponent<ModernHud>();
            hud.Build(this);
            map = new GameObject("Sea map").AddComponent<SeaMap>();
            map.Build(this);
            pause = new GameObject("Pause").AddComponent<PausePanel>();
            pause.Build();
            // (Nothing to save yet.)
            pause.saveButton.interactable = false;
            pause.onSave = () => false;
            hud.events.Add("Move with <b>W A S D</b>, turn with <b>Q</b> and <b>E</b>. Turn the mouse wheel to go far out, until you see the whole sea.", 24f);
            hud.events.Add("This is only to look at. The cities and vehicles are stand-ins, and nothing is saved.", 24f);
            Step(0f);
        }

        // ---------- Every frame ----------

        public void Step(float dt)
        {
            hud.Step(dt);
            map.Step();
            if (Paused) return;
            view.Step(dt);
            day.Step(dt, view.focus);
            pretend.Step(dt, cam, view.distance);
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
            look.Step(dt, view.focus, LandLook.GrassFrom(view.distance));
            TribeStageGame.SetShadows(Mathf.Clamp(view.distance * 1.5f, 150f, 520f));
            // The haze over the land is for looking along it: from high up there is less and less of it.
            if (finish != null) finish.sky.air = new Vector4(Mathf.Lerp(0.68f, 0.3f, view.Far), Mathf.Lerp(150f, 1500f, view.Far), Mathf.Lerp(34f, 60f, view.Far), 0f);
        }

        // ---------- Keys and mouse ----------

        public void HomeKey() => view.LookAt(Home, SeaCamera.CityDistance);

        void ReadInput(float dt)
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var way = Vector2.zero;
            if (kb != null)
            {
                if (kb.mKey.wasPressedThisFrame) { if (map.IsOpen) map.Close(); else map.Open(); }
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

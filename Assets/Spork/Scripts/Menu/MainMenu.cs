using System.Collections.Generic;
using Spork.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Spork.Menu
{
    /// The main menu: a solar system turning slowly behind the title and four buttons (New Game, Continue,
    /// Settings, Quit), with calm space music. New Game hides the buttons, flies the camera in to the home planet,
    /// fades to black and loads the cell stage, which starts on that planet with the asteroid cutscene.
    public class MainMenu : MonoBehaviour
    {
        public const string SceneName = "MainMenu", GameScene = "CellStage";
        /// How long the flight in to the home planet takes after New Game, and the fade to black at its end.
        public const float ZoomTime = 2.2f, FadeTime = 0.7f;
        /// At the end of the flight the home planet fills this share of the screen's height (as the cutscene opens).
        public const float HomeFill = 0.5f;

        [Header("Art")]
        public Material planetMaterial;
        public Material flatMaterial;
        public Texture2D logo;

        public Button newGame, continueGame, settingsButton, quit;
        public readonly List<Button> buttons = new List<Button>();
        public SettingsPanel settings;
        public SolarSystem system;
        /// The home planet (inside the solar system).
        public PlanetView planet;
        public CanvasGroup[] uiGroups;
        Camera cam;
        Vector3 camStart;
        public MenuSounds sounds;
        public Canvas canvas;
        public Text comingSoon;
        public Image fade;
        /// Time since New Game was pressed (below 0: not pressed).
        public float leaving = -1f;
        /// How many times Quit has been pressed (for checks).
        public int quits;

        static bool newGameRequested;
        /// The scene the menu asked for last, and how many loads it has asked for (for checks: in the editor's
        /// batch checks nothing really loads).
        public static string LastLoad;
        public static int Loads;

        /// True once (then false again): the cell stage asks this to know it was opened by New Game.
        public static bool TakeNewGameRequest()
        {
            bool r = newGameRequested;
            newGameRequested = false;
            return r;
        }

        public static bool NewGameRequested => newGameRequested;

        /// Shows the mouse pointer and lets it move freely (a stage may have hidden and held it).
        public static void FreeMouse()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// Loads a scene (only while playing; the checks just see LastLoad).
        public static void Load(string scene)
        {
            LastLoad = scene;
            Loads++;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            FreeMouse();
            if (Application.isPlaying) SceneManager.LoadScene(scene);
        }

        void Start()
        {
            // The fish stage hides and holds the mouse while swimming: make sure it's free here.
            FreeMouse();
            if (canvas == null) Build();
        }

        public void Build()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Gameplay.AutoSave.On = false;
            GameSettings.Apply();
            cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.02f, 0.015f, 0.05f);
            }
            RenderSettings.fog = false;

            // The sun sits in the middle-right; the planets go round it, the stars are all round the camera behind it.
            var ss = new GameObject("Solar system");
            ss.transform.position = new Vector3(3.7f, 0.55f, 0f);
            system = ss.AddComponent<SolarSystem>();
            var camPos = cam != null ? cam.transform.position : new Vector3(0f, 0f, -14f);
            system.Build(planetMaterial, flatMaterial, camPos);
            planet = system.Home.home;

            sounds = new GameObject("Menu sounds").AddComponent<MenuSounds>();
            sounds.Build(false);

            canvas = UiKit.MakeCanvas(new GameObject("Menu UI"), 20);
            var root = canvas.transform;

            var logoImg = UiKit.Rect("Logo", root).gameObject.AddComponent<RawImage>();
            logoImg.texture = logo;
            logoImg.raycastTarget = false;
            logoImg.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(70f, -330f), new Vector2(670f, -30f));
            if (logo == null) UiKit.Label(logoImg.transform, "Spork", 110, UiKit.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
            logoImg.gameObject.AddComponent<CanvasGroup>();

            var column = UiKit.Rect("Buttons", root).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(130f, -760f), new Vector2(470f, -360f));
            column.gameObject.AddComponent<CanvasGroup>();
            uiGroups = new[] { logoImg.GetComponent<CanvasGroup>(), column.GetComponent<CanvasGroup>() };
            newGame = Button(column, "New Game", 0, true, AskNewGame);
            continueGame = Button(column, "Continue", 1, false, ContinueGame);
            settingsButton = Button(column, "Settings", 2, false, OpenSettings);
            quit = Button(column, "Quit", 3, false, Quit);
            // With no saved game, Continue is greyed out, and says so when the pointer is over it.
            var saved = Gameplay.SaveGame.Read();
            continueGame.interactable = saved != null;
            // What Continue carries on with, next to the button.
            saveInfo = UiKit.Label(continueGame.transform, Gameplay.SaveGame.Describe(saved), 19, UiKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            saveInfo.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(18f, 0f), new Vector2(420f, 0f));
            saveInfo.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
            saveInfo.raycastTarget = false;
            comingSoon = UiKit.Label(continueGame.transform, NoSaveText, 20, UiKit.Muted, TextAnchor.MiddleLeft, FontStyle.Italic);
            comingSoon.rectTransform.Place(new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(18f, 0f), new Vector2(220f, 0f));
            comingSoon.gameObject.SetActive(false);
            var trigger = continueGame.gameObject.AddComponent<EventTrigger>();
            AddTrigger(trigger, EventTriggerType.PointerEnter, () => ShowSoon(true));
            AddTrigger(trigger, EventTriggerType.PointerExit, () => ShowSoon(false));

            settings = new GameObject("Settings panel").AddComponent<SettingsPanel>();
            settings.transform.SetParent(root, false);
            settings.Build(root, null);

            BuildAsk(root);

            fade = UiKit.Box(root, "Fade", new Color(0f, 0f, 0f, 0f));
            fade.rectTransform.Fill();
            fade.raycastTarget = false;
        }

        Button Button(RectTransform column, string label, int row, bool main, UnityEngine.Events.UnityAction click)
        {
            var b = UiKit.Btn(column, label, label, 30, main ? UiKit.Accent : UiKit.ButtonBg, main ? UiKit.AccentInk : UiKit.Ink, click);
            b.GetComponent<RectTransform>().Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -82f - row * 100f), new Vector2(0f, -row * 100f));
            buttons.Add(b);
            return b;
        }

        static void AddTrigger(EventTrigger t, EventTriggerType type, System.Action a)
        {
            var e = new EventTrigger.Entry { eventID = type };
            e.callback.AddListener(_ => a());
            t.triggers.Add(e);
        }

        public void ShowSoon(bool on)
        {
            if (comingSoon != null) comingSoon.gameObject.SetActive(on && !continueGame.interactable);
        }

        public const string NoSaveText = "No saved game yet";

        public Text saveInfo;
        /// "Start again?": asked by New Game when there is a saved game, which the new one will write over.
        public RectTransform ask;
        public Button askYes, askNo;
        public const string AskText = "Start a new game?\nYour saved game will be replaced as soon as the new game saves.";
        public bool Asking => ask != null && ask.gameObject.activeSelf;

        void BuildAsk(Transform root)
        {
            ask = UiKit.Box(root, "New game?", new Color(0f, 0f, 0.03f, 0.6f)).rectTransform.Fill();
            var box = UiKit.Box(ask, "Card", UiKit.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-330f, -130f), new Vector2(330f, 130f));
            UiKit.Label(box, AskText, 24, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform
                .Place(Vector2.zero, Vector2.one, new Vector2(24f, 90f), new Vector2(-24f, -16f));
            askNo = UiKit.Btn(box, "No", "Go back", 24, UiKit.Accent, UiKit.AccentInk, () => ask.gameObject.SetActive(false));
            askNo.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-250f, 24f), new Vector2(-10f, 82f));
            askYes = UiKit.Btn(box, "Yes", "New game", 24, UiKit.ButtonBg, UiKit.Ink, () => { ask.gameObject.SetActive(false); NewGame(); });
            askYes.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(10f, 24f), new Vector2(250f, 82f));
            ask.gameObject.SetActive(false);
        }

        /// The New Game button: asks first if there is a saved game.
        public void AskNewGame()
        {
            if (leaving >= 0f) return;
            if (Gameplay.SaveGame.Exists) ask.gameObject.SetActive(true);
            else NewGame();
        }

        /// Continue: carries on from the saved game, in the stage it was saved in.
        public void ContinueGame()
        {
            if (leaving >= 0f) return;
            var scene = Gameplay.SaveGame.Continue();
            if (scene == null) return;
            Gameplay.AutoSave.On = true;
            Load(scene);
        }

        public void NewGame()
        {
            if (leaving >= 0f) return;
            leaving = 0f;
            foreach (var b in buttons) b.interactable = false;
            // If home was blown up just now, it is back at once: the camera needs a planet to fly to.
            if (system != null) system.Restore(system.Home);
            if (cam != null)
            {
                camStart = cam.transform.position;
            }
        }

        public void OpenSettings() => settings.Open();

        public void Quit()
        {
            quits++;
            if (!Application.isPlaying) return;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void Update()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                if (!overUi) Click(mouse.position.ReadValue());
            }
            // Esc closes whatever is open over the menu.
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Escape();
            Step(Time.unscaledDeltaTime);
        }

        public void Escape()
        {
            if (Asking) ask.gameObject.SetActive(false);
            else if (settings != null && settings.IsOpen) settings.Close();
        }

        /// A click on the screen (not on a button): a planet under it blows up. A little hidden joke.
        public bool Click(Vector2 screen)
        {
            if (leaving >= 0f || system == null || Asking || (settings != null && settings.IsOpen)) return false;
            var b = system.BodyAt(screen, cam);
            if (b == null) return false;
            system.Explode(b);
            if (sounds != null) sounds.Explode();
            return true;
        }

        /// Where the camera ends its flight: straight in front of the home planet, near enough that it fills HomeFill
        /// of the screen's height.
        public Vector3 HomeView()
        {
            float fov = cam != null ? cam.fieldOfView : 45f;
            float d = planet.radius / (HomeFill * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad));
            return planet.transform.position - Vector3.forward * d;
        }

        /// One frame, dt seconds long: after New Game the title and buttons fade away, the camera flies in to the
        /// home planet (following it along its path), the music fades, and at the end the screen goes black and the
        /// cell stage loads.
        public void Step(float dt)
        {
            if (leaving < 0f) return;
            leaving += dt;
            float k = Mathf.Clamp01(leaving / ZoomTime);
            if (uiGroups != null)
                foreach (var g in uiGroups) if (g != null) g.alpha = 1f - Mathf.Clamp01(leaving / 0.5f);
            if (cam != null && planet != null)
                cam.transform.position = Vector3.Lerp(camStart, HomeView(), Mathf.SmoothStep(0f, 1f, k));
            float black = Mathf.Clamp01((leaving - (ZoomTime - FadeTime)) / FadeTime);
            if (fade != null) fade.color = new Color(0f, 0f, 0f, black);
            if (sounds != null)
            {
                sounds.musicFade = 1f - k;
                sounds.StepVolumes();
            }
            if (leaving >= ZoomTime && !started)
            {
                started = true;
                newGameRequested = true;
                Gameplay.AutoSave.On = true;
                Load(GameScene);
            }
        }

        bool started;
    }
}

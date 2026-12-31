using System.Collections.Generic;
using Spork.Cell;
using Spork.Fish;
using Spork.Menu;
using Spork.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Spork.FishStage
{
    /// Sets up and runs the fish stage: the bay, the player's fish, the camera, food, the brain bar and objectives,
    /// and (as they're added) other fish, the fish editor and the ending.
    public class FishStageGame : MonoBehaviour
    {
        public enum Mode { Editing, Swimming, Transition, Ending }

        [Header("Shared with the cell stage")]
        public Material partMaterial;
        public Material glowMaterial;
        public Material seaweedMaterial;
        public Material meatMaterial;
        public Material stoneMaterial;
        public Material shellMaterial;
        public Material bubbleMaterial;

        [Header("The bay")]
        public Material sandMaterial;
        public Material rockMaterial;
        public Material caveMaterial;
        public Material waterMaterial;
        public Material blobMaterial;
        [Tooltip("Pictures of the fish parts for the editor, named by part id.")]
        public Texture2D[] partIcons;

        public static FishStageGame Instance { get; private set; }

        public Mode mode;
        public FishDesign design;
        public int dna;
        public Objectives objectives = new Objectives();
        /// True once the player has found the cave and made it home.
        public bool hasHome;
        /// The background music while swimming.
        public Spork.Menu.CreatorMusic seaMusic;
        /// The fish creator's music, the same as the cell creator's: it comes in as the sea music fades out.
        public Spork.Menu.CreatorMusic creatorMusic;
        /// The sound effects.
        public FishSounds sounds;
        /// The ending scene.
        public ShoreCrawl shore;
        int lastSwish;

        /// A tail whoosh for every swish of the tail while actually swimming (not when just drifting or turning still).
        void SwishSound()
        {
            int now = player.body.swishes;
            if (now == lastSwish) return;
            lastSwish = now;
            if (player.move != Vector2.zero && player.velocity.magnitude > 0.5f) sounds.Swish();
        }

        public Bay bay;
        public FishPlayer player;
        public FishCamera cam;
        public FishFood food;
        public FishCreatures creatures;
        public InkClouds ink;
        public FishMating mating;
        /// The lost young, the pearls and the rock that fell from the sky.
        public FishQuests quests;
        public PausePanel pause;
        public FishHud hud;
        public FishEditor editor;
        public FishMaker maker;
        /// False until the player first leaves the editor (the first swim shows the how-to-swim message).
        public bool hasSwum;
        public readonly List<Transform> caveGlow = new List<Transform>();

        /// Extra DNA to spend on the fish at the start, on top of what the cell had left (at most MaxCarriedDna of that comes along).
        public const int StartBonusDna = 10, MaxCarriedDna = 30;
        /// The DNA the fish starts with, from what the cell had left.
        public static int StartDna(int cellDna) => Mathf.Clamp(cellDna, 0, MaxCarriedDna) + StartBonusDna;
        public const int PlantDna = 4, MeatDna = 6;
        /// How much bigger the fish gets with each brain segment.
        public const float GrowthPerBrain = 0.12f;
        /// How close the mouth has to be to food to eat it (times the fish's size).
        public const float MouthReach = 0.55f;
        /// Typing this while swimming finishes the current objective (for testing). Players aren't told about it.
        public const string ObjectiveCode = "lvlup";
        /// Typing this while swimming opens the designer's fish maker.
        public const string MakerCode = "sporkfsh";

        float clock;
        string typed = "";

        void Start()
        {
            BuildWorld();
            var saved = Gameplay.SaveGame.TakePending(Gameplay.StageHandoff.FishScene);
            if (saved != null) LoadSave(saved);
            else Begin(Gameplay.StageHandoff.Take());
        }

        /// Save (pause menu): writes the fish, DNA, the objectives, the home cave, and where the fish is.
        public bool Save() => Gameplay.SaveGame.Write(new Gameplay.SaveData
        {
            stage = Gameplay.StageHandoff.FishScene, fish = design.Clone(), dna = dna, goal = (int)objectives.current,
            foodEaten = objectives.foodEaten, youngHome = objectives.youngHome, pearls = objectives.pearls, hasHome = hasHome, position = player.transform.position,
            yaw = player.transform.eulerAngles.y, health = player.health
        });

        /// Continue: carries on from a save, swimming where the fish was when it was saved.
        public void LoadSave(Gameplay.SaveData s)
        {
            design = s.fish ?? FishDesign.Starter();
            dna = s.dna;
            objectives.current = (Goal)Mathf.Clamp(s.goal, 0, (int)Goal.Shore);
            objectives.foodEaten = s.foodEaten;
            objectives.youngHome = Mathf.Clamp(s.youngHome, 0, Objectives.YoungNeeded);
            objectives.pearls = s.pearls;
            hasHome = s.hasHome || objectives.current > Goal.FindCave;
            hasSwum = true;
            player.Apply(design);
            player.SetSize(1f + GrowthPerBrain * objectives.BrainLevel);
            player.health = Mathf.Clamp(s.health, 0.2f, 1f);
            player.transform.SetPositionAndRotation(bay.ConstrainOwn(s.position, player.Radius), Quaternion.Euler(0f, s.yaw, 0f));
            cam.yaw = s.yaw;
            cam.follow = true;
            cam.Snap();
            mode = Mode.Swimming;
            hud.Show(true);
            RefreshHud();
            UpdateBlind(0f, true);
            if (objectives.current == Goal.Intruder) OnIntruderObjective?.Invoke();
            quests.Begin(objectives.current);
            hud.Toast("Welcome back! " + design.name + " carries on where you saved.");
        }

        /// Starts the stage with the cell from the cell stage turned into a fish (or the starter fish if there is none).
        public void Begin((CellDesign cell, int dna) handoff)
        {
            design = handoff.cell != null ? FishDesign.FromCell(handoff.cell) : FishDesign.Starter();
            dna = StartDna(handoff.dna);
            player.Apply(design);
            OpenEditor(true);
        }

        public readonly Gameplay.AutoSave autoSave = new Gameplay.AutoSave();

        /// Saves the game by itself now and then, while swimming.
        public void StepAutoSave(float dt)
        {
            if (mode == Mode.Swimming && !Paused && autoSave.Step(dt, Save)) hud.Pop("Game saved");
        }

        void OnApplicationQuit()
        {
            if (Gameplay.AutoSave.On && mode == Mode.Swimming) Save();
        }

        // ---------- The editor and the fish maker ----------

        Dictionary<string, Texture2D> icons;

        /// The picture of a part for the editor's list (null if there isn't one).
        public Texture2D Icon(string partId)
        {
            if (icons == null)
            {
                icons = new Dictionary<string, Texture2D>();
                if (partIcons != null)
                    foreach (var t in partIcons)
                        if (t != null) icons[t.name] = t;
            }
            return icons.TryGetValue(partId, out var tex) ? tex : null;
        }

        public bool PointerOverUI => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        /// Opens the fish editor on the player's fish. newFish: the first time, straight after the cell stage.
        public void OpenEditor(bool newFish = false)
        {
            mode = Mode.Editing;
            cam.follow = false;
            hud.Show(false);
            editor.Open(design, dna, newFish);
        }

        /// The editor's Done (or Swim!): the fish takes its new shape and swims off.
        public void CloseEditor(FishDesign d, int dnaLeft)
        {
            dna = dnaLeft;
            hud.Show(true);
            autoSave.Soon();
            if (!hasSwum)
            {
                hasSwum = true;
                StartSwimming(d);
                return;
            }
            bool hadInk = player.stats.ink > 0f;
            design = d;
            player.Apply(design);
            player.SetSize(1f + GrowthPerBrain * objectives.BrainLevel);
            creatures.UpdateFriends();
            quests.Redress();
            cam.follow = true;
            cam.Snap();
            mode = Mode.Swimming;
            RefreshHud();
            OnEditorClosed?.Invoke();
            // A new ink sack: say how to use it (after the hatching message, which it adds to).
            if (!hadInk && player.stats.ink > 0f) hud.Toast((hud.LastToast.Contains("hatched") ? hud.LastToast + " " : "") + InkHowTo, 11f);
        }

        /// Called after the editor closes mid-stage (mating hatches the egg here).
        public System.Action OnEditorClosed;

        public void OpenMaker()
        {
            mode = Mode.Editing;
            cam.follow = false;
            hud.Show(false);
            maker.Show(true);
        }

        public void CloseMaker()
        {
            maker.Show(false);
            hud.Show(true);
            creatures.Rebuild();
            cam.follow = true;
            cam.Snap();
            mode = Mode.Swimming;
        }

        /// The maker's New or Edit: the editor opens on that fish, then the list comes back.
        public void EditFish(FishEntry e, System.Action<FishEntry> done)
        {
            maker.Show(false);
            editor.OpenForMaker(e, saved =>
            {
                done(saved);
                maker.Show(true);
            });
        }

        public SeaView view;
        public SeaLife life;

        public void BuildWorld()
        {
            Instance = this;
            CellAssets.part = partMaterial;
            CellAssets.glow = glowMaterial;
            Atmosphere(Camera.main);
            objectives = new Objectives();
            hasHome = false;

            bay = new GameObject("Bay").AddComponent<Bay>();
            bay.Build(sandMaterial, rockMaterial, caveMaterial, waterMaterial, stoneMaterial, shellMaterial, seaweedMaterial);
            food = new GameObject("Food").AddComponent<FishFood>();
            food.Init(bay, seaweedMaterial, meatMaterial);
            MakeCaveGlow();
            view = new GameObject("Sea view").AddComponent<SeaView>();
            view.Init(Camera.main, bay.garden);
            life = new GameObject("Sea life").AddComponent<SeaLife>();
            life.Init(bay);
            // Strong sunlight, so things stand out from their shadows.
            var sun = FindAnyObjectByType<Light>();
            if (sun != null) { sun.intensity = 1.6f; sun.shadowStrength = 0.72f; }

            var go = new GameObject("Player fish");
            go.AddComponent<FishBody>();
            player = go.AddComponent<FishPlayer>();
            player.bay = bay;
            go.transform.SetPositionAndRotation(Bay.StartSpot, Quaternion.LookRotation(Vector3.forward));

            var camera = Camera.main;
            cam = camera.GetComponent<FishCamera>();
            if (cam == null) cam = camera.gameObject.AddComponent<FishCamera>();
            player.cam = cam;
            design = FishDesign.Starter();
            player.Apply(design);
            cam.Init(camera, player.transform, bay);
            Gameplay.Finish.On(camera, Gameplay.Finish.Kind.Sea);

            ink = new GameObject("Ink").AddComponent<InkClouds>();
            ink.Init(blobMaterial);
            creatures = new GameObject("Fish").AddComponent<FishCreatures>();
            creatures.Init(this);
            OnIntruderObjective = () => creatures.SpawnIntruder();
            mating = new GameObject("Mating").AddComponent<FishMating>();
            mating.Init(this);
            quests = new GameObject("Quests").AddComponent<FishQuests>();
            quests.Init(this);
            // The ending: crawling up the beach when the fish reaches the shore.
            shore = new GameObject("Shore crawl").AddComponent<ShoreCrawl>();
            shore.Init(this);
            OnReachedShore += shore.Begin;
            OnEditorClosed = () => mating.Hatch();
            hud = new GameObject("HUD").AddComponent<FishHud>();
            hud.Build(this);
            editor = new GameObject("Fish editor").AddComponent<FishEditor>();
            editor.Init(this);
            maker = new GameObject("Fish maker").AddComponent<FishMaker>();
            maker.Init(this);
            // Background music: "Deep current, no bells", playing in the sea (it fades out while the editor is open).
            seaMusic = new GameObject("Sea music").AddComponent<Spork.Menu.CreatorMusic>();
            seaMusic.Build(Spork.Menu.MenuSounds.FishTuneName, Spork.Menu.MenuSounds.FishMusicBase);
            seaMusic.isOpen = () => mode != Mode.Editing;
            creatorMusic = new GameObject("Creator music").AddComponent<Spork.Menu.CreatorMusic>();
            creatorMusic.Build();
            creatorMusic.isOpen = () => mode == Mode.Editing && editor != null && editor.IsOpen;
            sounds = new GameObject("Fish sounds").AddComponent<FishSounds>();
            sounds.Build();
            pause = new GameObject("Pause").AddComponent<PausePanel>();
            pause.Build();
            pause.onSave = Save;
            if (Keyboard.current != null) Keyboard.current.onTextInput += OnTyped;
            mode = Mode.Swimming;
            RefreshHud();
        }

        /// Underwater light: blue-green fog, light from above.
        public static void Atmosphere(Camera c)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = SeaView.WaterMurk;
            RenderSettings.fogColor = Bay.Water;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.7f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.24f, 0.45f, 0.54f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.27f, 0.25f);
            RenderSettings.skybox = Sea.Look("SeaSky");
            Sea.Sunlight(0.75f, Bay.WaterY, 0.85f);
            if (c != null)
            {
                c.clearFlags = CameraClearFlags.Skybox;
                c.backgroundColor = Bay.Water;
            }
        }

        public void StartSwimming(FishDesign d)
        {
            design = d;
            player.Apply(design);
            player.SetSize(1f + GrowthPerBrain * objectives.BrainLevel);
            cam.follow = true;
            cam.Snap();
            mode = Mode.Swimming;
            RefreshHud();
            UpdateBlind(0f, true);
            hud.Toast(design.name + " is a fish now! Swim with W and the mouse. Find a cave to call home." + (player.stats.ink > 0f ? " Press Q to squirt ink." : ""), player.stats.ink > 0f ? 9f : 6f);
        }

        /// A fish with no eyes is blind: the screen is dark all round it, apart from a small clear circle on the fish.
        public bool Blind => player.stats.sight <= 0f;

        void UpdateBlind(float dt, bool instant)
        {
            hud.SetBlind(Blind, instant);
            hud.PlaceBlind(cam.Cam, player.transform.position, player.Radius);
            hud.StepBlind(dt);
        }

        public void RefreshHud()
        {
            hud.SetDna(dna);
            hud.SetBrain(objectives.BrainLevel);
            hud.SetObjective(objectives.Text);
            hud.SetHealth(player.health);
            hud.SetStamina(player.stamina, player.tired);
        }

        // ---------- The cave's glow ----------

        /// Soft golden lights drifting at the cave's mouth, until it becomes home.
        void MakeCaveGlow()
        {
            for (int i = 0; i < 7; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                g.name = "cave glow";
                CellAssets.Kill(g.GetComponent<Collider>());
                g.transform.SetParent(bay.transform, false);
                g.transform.localScale = Vector3.one * (0.18f + 0.06f * (i % 3));
                var r = g.GetComponent<Renderer>();
                r.sharedMaterial = glowMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                CellAssets.Tint(r, new Color(1.6f, 1.3f, 0.6f));
                caveGlow.Add(g.transform);
            }
            StepCaveGlow(0f);
        }

        void StepCaveGlow(float t)
        {
            var mouth = bay.caveCentre + bay.caveOpening * (Bay.CaveOuter + 0.6f);
            for (int i = 0; i < caveGlow.Count; i++)
            {
                caveGlow[i].gameObject.SetActive(!hasHome);
                float a = t * 0.7f + i * 0.9f;
                caveGlow[i].position = mouth + new Vector3(Mathf.Sin(a) * 1.8f, Mathf.Sin(a * 1.3f + i) * 1.2f, Mathf.Cos(a * 0.8f) * 1.8f);
            }
        }

        // ---------- Eating, DNA, the brain ----------

        /// How long the left click has to be held to eat a tuft of seaweed, and how long the eating tip stays up.
        public const float MunchTime = 1f, EatingTipTime = 14f;
        /// While munching, the mouth can drift this many times its reach from the tuft before the munch starts again.
        public const float MunchSlack = 3.5f;
        /// The seaweed being munched now, and how long it's been munched for.
        public FishFoodItem munching;
        public float munched;

        /// Meat in reach of a meat mouth is eaten at once. Seaweed in reach of a plant mouth is eaten by holding the left
        /// click on it for MunchTime seconds (letting go, or moving off it, starts again).
        void TryEat(float dt)
        {
            var s = player.stats;
            float reach = MouthReach * player.size;
            if (s.CanEatMeat)
            {
                var m = food.Reachable(player.body.MouthPoint, reach, false, true);
                if (m != null) Eat(m);
            }
            // A tuft already being munched stays the one being munched while the mouth is still roughly at it, so drifting
            // a little doesn't start the munch again.
            var plant = s.CanEatPlants && munching != null && munching.Active && food.Gap(munching, player.body.MouthPoint) < reach * MunchSlack
                ? munching
                : s.CanEatPlants ? food.Reachable(player.body.MouthPoint, reach, true, false) : null;
            if (plant == null || !player.clickHeld)
            {
                munching = null;
                munched = 0f;
                hud.SetMunch(plant != null ? 0f : (float?)null);
                return;
            }
            if (plant != munching)
            {
                munching = plant;
                munched = 0f;
            }
            float before = munched;
            munched += dt;
            // Little nibbles while it munches.
            var mouth = player.body.Mouth;
            if (Mathf.Floor(munched / 0.3f) > Mathf.Floor(before / 0.3f))
            {
                if (mouth != null) mouth.Act(player.clock);
                sounds?.Crunch();
            }
            hud.SetMunch(Mathf.Max(0.01f, munched / MunchTime));
            if (munched < MunchTime) return;
            munching = null;
            munched = 0f;
            hud.SetMunch(null);
            Eat(plant);
        }

        /// Whether the mouth is at a tuft of seaweed this fish can eat (left click there munches instead of biting).
        bool AtSeaweed => player.stats.CanEatPlants && food.Reachable(player.body.MouthPoint, MouthReach * player.size, true, false) != null;

        // ---------- Other fish, biting, ink ----------

        /// The player swallowed a small fish whole: it counts as a piece of meat.
        public void SwallowFish(FishCreature c)
        {
            var mouth = player.body.Mouth;
            sounds?.Crunch();
            if (mouth != null) mouth.Act(player.clock);
            player.Heal(FishPlayer.FoodHeal);
            Gain(MeatDna);
            if (objectives.Ate()) CompleteObjective();
            else if (objectives.current == Goal.EatFood) hud.SetObjective(objectives.Text);
        }

        public void PlayerHurt(float damage)
        {
            if (Dying || mode != Mode.Swimming) return;
            player.Hurt(damage);
            Gameplay.Finish.Splash(player.transform.position, player.Radius);
            hud.Hurt();
            hud.SetHealth(player.health);
        }

        /// The intruder has left the cave: the next brain segment fills.
        public void IntruderGone()
        {
            if (objectives.current == Goal.Intruder) CompleteObjective();
        }

        bool toldNoBite;

        /// Left click: a meat mouth bites the fish in front of it (friends join in). Other mouths can't bite.
        void TryBite()
        {
            if (!player.bitePressed) return;
            player.bitePressed = false;
            var mouth = player.body.Mouth;
            if (!player.stats.CanEatMeat)
            {
                // Clicking at seaweed is eating, not trying to bite.
                if (AtSeaweed) return;
                if (!toldNoBite) hud.Toast("Your mouth can't bite. Plant-eaters get away by sprinting (Shift) and with ink.");
                toldNoBite = true;
                return;
            }
            if (mouth != null) mouth.Act(player.clock);
            var c = creatures.Touching(player.body.MouthPoint, 0.9f * player.size);
            if (c == null) return;
            creatures.PlayerBit(c, FishCreatures.PlayerBite * Mathf.Max(0.3f, player.stats.bite));
            foreach (var f in creatures.all)
                if (f.role == FishCreature.Role.Friend && c != null && creatures.all.Contains(c)) f.prey = c;
        }

        /// Q: squirts ink if the fish has an ink sack that's full. Chasers lose track; the intruder takes fright.
        /// The ink messages: how to use it, and the warning when a predator is chasing.
        public const string InkHowTo = "Your fish has an ink sack! Press Q to squirt a cloud of ink: fish chasing you lose sight of you. The Ink bar (bottom left) shows when it's full again.";
        public const string InkWarning = "A predator is chasing you! Press Q to squirt ink and hide.";
        /// The chase warning shows at most this often (seconds).
        public const float InkWarnGap = 25f;
        float lastInkWarn = -999f;

        void TryInk()
        {
            bool hasInk = player.stats.ink > 0f;
            hud.SetInk(hasInk ? ink.Charge : (float?)null);
            // Being chased with ink ready: say what Q does.
            if (hasInk && ink.Ready && clock - lastInkWarn > InkWarnGap && creatures.PredatorChasing)
            {
                lastInkWarn = clock;
                hud.Toast(InkWarning, 5f);
            }
            if (!player.inkPressed) return;
            player.inkPressed = false;
            if (!hasInk) return;
            if (!ink.Ready)
            {
                hud.Toast("Your ink sack is still filling up: watch the Ink bar.", 3f);
                return;
            }
            if (!ink.Squirt(player.transform.position - player.transform.forward * player.Radius, -player.transform.forward)) return;
            hud.Pop("Hidden!");
            var sack = player.body.PartVisualOf("inksack");
            if (sack != null) sack.Act(player.clock);
            foreach (var c in creatures.all)
            {
                float d = (c.transform.position - player.transform.position).magnitude;
                if (c.Kind == Fish.FishKind.Predator && d < 30f) { c.lostUntil = c.clock + InkClouds.HideTime; c.chaseUntil = 0f; c.restUntil = c.clock + InkClouds.HideTime; }
                if (c.role == FishCreature.Role.Intruder && d < 8f) creatures.Scare(c);
            }
        }

        public void Eat(FishFoodItem f)
        {
            food.Eat(f);
            sounds?.Crunch();
            var mouth = player.body.Mouth;
            if (mouth != null) mouth.Act(player.clock);
            player.Heal(FishPlayer.FoodHeal);
            Gain(f.plant ? PlantDna : MeatDna);
            if (objectives.Ate()) CompleteObjective();
            else if (objectives.current == Goal.EatFood) hud.SetObjective(objectives.Text);
        }

        public void Gain(int gain)
        {
            dna += gain;
            hud.SetDna(dna);
            if (gain > 0) hud.Pop("+" + gain + " DNA");
        }

        /// The current objective is done: the next brain segment fills, the brain (and the fish) grow, and the next objective appears.
        public void CompleteObjective()
        {
            var was = objectives.current;
            if (was >= Goal.Done) return;
            var next = objectives.Complete();
            // The cave just became home: its how-to-eat message stays up, so the mating reminder waits until a later visit.
            if (was == Goal.FindCave) lastMateHint = clock;
            if (was < Goal.Shore)
            {
                player.SetSize(1f + GrowthPerBrain * objectives.BrainLevel);
                hud.SetBrain(objectives.BrainLevel);
                hud.Toast(BrainMessage(was, next), was == Goal.FindCave ? EatingTipTime : was == Goal.EatFood ? 6f : 9f);
                OnBrainUp?.Invoke(objectives.BrainLevel);
            }
            hud.SetObjective(objectives.Text);
            quests.Begin(next);
            if (next == Goal.Intruder) OnIntruderObjective?.Invoke();
            if (next == Goal.Done) OnReachedShore?.Invoke();
        }

        /// Hooks for the parts of the stage added later (friends, the intruder, the ending).
        public System.Action<int> OnBrainUp;
        public System.Action OnIntruderObjective, OnReachedShore;

        /// How this fish eats, by its mouth. The arrow points at the nearest food it can eat.
        public string EatingTip
        {
            get
            {
                var s = player.stats;
                if (s.CanEatPlants && s.CanEatMeat) return "Red meat is eaten by touching it. For green seaweed, put your mouth on it and hold left click. Follow the arrow.";
                if (s.CanEatPlants) return "Plant-eaters eat the green seaweed on the seabed: put your mouth on it and hold left click. Follow the arrow.";
                if (s.CanEatMeat) return "Meat-eaters bite fish (left click) and eat the red meat they drop. Follow the arrow.";
                return "";
            }
        }

        string BrainMessage(Goal done, Goal next)
        {
            switch (done)
            {
                case Goal.FindCave: return "This cave is your home now. Your brain grew! Next: eat " + Objectives.FoodNeeded + " food. " + EatingTip;
                case Goal.EatFood: return "Your brain grew! Something is moving in your cave...";
                case Goal.Intruder: return "Your brain grew! The intruder scared your young away: they are lost in the bay. Find all " + Objectives.YoungNeeded + ", swim up to them, and they'll follow you home.";
                case Goal.Young: return "Your young are safe, and your brain grew! Something shines on the seabed: find " + Objectives.PearlsNeeded + " glowing pearls.";
                case Goal.Pearls: return "Your brain grew! A glowing rock fell from the sky long ago. It lies in the deepest part of the bay: go and find it.";
                default: return "The shard lights up your cave, and your brain is as big as it gets! It's time to leave the water: swim to the shore.";
            }
        }

        /// Where the arrow points for the current objective, or null.
        public Vector3? ObjectivePlace()
        {
            switch (objectives.current)
            {
                case Goal.FindCave: return bay.caveCentre + bay.caveOpening * Bay.CaveOuter;
                case Goal.EatFood:
                {
                    // The nearest food this fish's mouth can eat: seaweed for plant-eaters, meat for meat-eaters.
                    var s = player.stats;
                    var f = food.Nearest(player.transform.position, s.CanEatPlants, s.CanEatMeat);
                    // No meat lying about: a meat-eater is shown the nearest small fish to catch.
                    if (f == null)
                    {
                        var prey = s.CanEatMeat && creatures != null ? creatures.NearestPrey(player.transform.position) : null;
                        return prey != null ? prey.transform.position : (Vector3?)null;
                    }
                    return f.transform.position + (f.plant ? Vector3.up * 0.75f * f.transform.localScale.y : Vector3.zero);
                }
                case Goal.Intruder: return bay.caveCentre;
                case Goal.Young:
                case Goal.Pearls:
                case Goal.Star: return quests.Place();
                case Goal.Shore:
                {
                    var p = player.transform.position;
                    return new Vector3(Mathf.Clamp(p.x, -Bay.HalfWidth + 20f, Bay.HalfWidth - 20f), -0.5f, Bay.ShoreZ - 4f);
                }
                default: return null;
            }
        }

        /// The shore: water this shallow near the beach counts as reaching it.
        public const float ShoreDepth = 2.2f;
        public bool AtShore(Vector3 p) => p.z > Bay.ShoreZ - 20f && Bay.DepthAt(p.x, p.z) < ShoreDepth + player.Radius;

        void CheckObjectives()
        {
            var p = player.transform.position;
            switch (objectives.current)
            {
                case Goal.FindCave:
                    if (bay.InCave(p))
                    {
                        hasHome = true;
                        CompleteObjective();
                    }
                    break;
                case Goal.Shore:
                    if (AtShore(p)) CompleteObjective();
                    break;
            }
        }

        // ---------- Dying ----------

        /// How long the dead fish shows belly up before it wakes in its cave (the fade takes the last 0.8 s).
        public const float DeathTime = 2.2f, WakeFade = 0.8f;
        public float deadFor = -1f;
        public bool Dying => deadFor >= 0f;

        void StepDying(float dt)
        {
            deadFor += dt;
            var dark = new Color(0.25f, 0f, 0.02f);
            if (deadFor < DeathTime)
            {
                float k = Mathf.Clamp01(deadFor / 0.7f);
                var up = Quaternion.LookRotation(Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized + Vector3.forward * 1e-4f);
                player.transform.rotation = up * Quaternion.Euler(0f, 0f, 180f * k * k * (3f - 2f * k));
                player.transform.position += Vector3.up * 0.4f * dt;
                hud.SetFade(dark, Mathf.InverseLerp(DeathTime - WakeFade, DeathTime, deadFor));
                return;
            }
            if (deadFor < DeathTime + dt * 1.5f) WakeUp();
            float f = 1f - (deadFor - DeathTime) / WakeFade;
            hud.SetFade(dark, f);
            if (f <= 0f)
            {
                deadFor = -1f;
                mode = Mode.Swimming;
                hud.Toast(hasHome ? "You were eaten! You woke up in your cave." : "You were eaten! You woke up somewhere quiet.");
            }
        }

        /// Wakes the fish with full health: in the cave if it has one, otherwise back where it started.
        void WakeUp()
        {
            var spot = hasHome ? bay.caveCentre + Vector3.down * 1f : Bay.StartSpot;
            player.transform.position = bay.ConstrainOwn(spot, player.Radius);
            player.transform.rotation = Quaternion.LookRotation(hasHome ? new Vector3(bay.caveOpening.x, 0f, bay.caveOpening.z) : Vector3.forward);
            player.velocity = Vector3.zero;
            player.health = 1f;
            cam.yaw = player.transform.eulerAngles.y;
            cam.Snap();
        }

        /// E: call a mate (only in the home cave). Swimming into the home cave reminds the player how, now and then.
        void TryMate()
        {
            bool inHome = hasHome && bay.InCave(player.transform.position);
            // The Call mate button unlocks (its padlock goes) while the fish is in its home cave.
            if (hud.MateUnlocked != inHome) hud.SetMateUnlocked(inHome);
            if (inHome && !wasInHome && clock - lastMateHint > MateHintGap && !mating.Active)
            {
                lastMateHint = clock;
                hud.Toast("This is your home. Press E to call a mate and change your fish.", 6f);
            }
            wasInHome = inHome;
            if (!player.matePressed) return;
            player.matePressed = false;
            mating.Call();
        }

        /// How often (seconds) swimming into the cave shows the how-to-mate reminder.
        public const float MateHintGap = 90f;
        float lastMateHint = -999f;
        bool wasInHome;

        public void PlayerDied()
        {
            if (Dying) return;
            mating.Cancel();
            quests.PlayerDied();
            mode = Mode.Transition;
            deadFor = 0f;
        }

        // ---------- Running ----------

        public bool Paused => pause != null && pause.IsOpen;

        /// Runs the stage for dt seconds (Update calls this; the checks call it directly).
        public void Step(float dt)
        {
            if (Paused) return;
            clock += dt;
            food.Step(dt, cam.Cam);
            life.Step(dt, player.transform.position, cam.Cam.transform.position);
            ink.Step(dt, cam.Cam);
            StepCaveGlow(clock);
            mating.Step(dt);
            if (Dying)
            {
                hud.SetMunch(null);
                StepDying(dt);
                return;
            }
            if (mode == Mode.Ending)
            {
                shore.Step(dt);
                return;
            }
            if (mode == Mode.Swimming)
            {
                player.Step(dt);
                cam.Step(dt);
                if (player.health <= 0f) { PlayerDied(); return; }
                TryEat(dt);
                SwishSound();
                TryBite();
                TryInk();
                TryMate();
                creatures.Step(dt);
                CheckObjectives();
                quests.Step(dt);
                hud.SetStamina(player.stamina, player.tired);
                hud.StepStamina(player.Sprinting, dt);
                hud.SetHealth(player.health);
                hud.PointAt(ObjectivePlace(), cam.Cam, dt, player.transform.position);
                UpdateBlind(dt, false);
            }
        }

        void OnTyped(char ch)
        {
            if (mode != Mode.Swimming || Paused) return;
            typed += char.ToLowerInvariant(ch);
            if (typed.Length > 16) typed = typed.Substring(typed.Length - 16);
            if (typed.EndsWith(MakerCode))
            {
                typed = "";
                OpenMaker();
            }
            else if (typed.EndsWith(ObjectiveCode))
            {
                typed = "";
                if (objectives.current == Goal.FindCave) hasHome = true;
                CompleteObjective();
            }
        }

        void OnDestroy()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput -= OnTyped;
            // Leaving the fish stage: give the mouse back (otherwise the next screen keeps hiding it on every click).
            Spork.Menu.MainMenu.FreeMouse();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (pause.IsOpen) pause.Escape();
                else if (mode == Mode.Swimming) pause.Open();
            }
            // The mouse turns the fish while swimming, so the pointer is hidden and held; it's freed for menus.
            bool locked = mode == Mode.Swimming && !Paused && Application.isFocused;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
            if (mode == Mode.Swimming && !Paused) player.ReadInput();
            Step(Time.deltaTime);
            StepAutoSave(Time.deltaTime);
        }
    }
}

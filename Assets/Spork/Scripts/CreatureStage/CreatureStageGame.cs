using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.Fish;
using Spork.Menu;
using Spork.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spork.CreatureStage
{
    /// Sets up and runs the creature stage: the island, the player's creature and the camera, food, the brain bar and XP
    /// (and, as they're added, the other species, the editor and the ending).
    public class CreatureStageGame : MonoBehaviour
    {
        public enum Mode { Editing, Walking, Transition, Ending }

        [Header("Shared with the other stages")]
        public Material partMaterial;
        public Material glowMaterial;
        public Material meatMaterial;
        public Material waterMaterial;
        /// The ground's material (Spork/LandGround: coloured smoothly from the ground mesh's corners).
        public Material groundMaterial;

        public static CreatureStageGame Instance { get; private set; }

        public Mode mode;
        public CreatureDesign design;
        public int dna;
        /// Everything that fills the brain bar (see Brain).
        public int xp;
        public Island island;
        public LandPlayer player;
        public LandCamera cam;
        public LandFood food;
        public Wildlife wild;
        public LandHud hud;
        public CreatureEditor editor;
        public SpeciesMaker maker;
        /// Pictures of the parts for the editor's list (made by the builder; named by part id).
        public Texture2D[] partIcons;
        /// The parts found so far: the starter extras, the parts the fish brought, and whatever has been found since.
        public readonly HashSet<string> unlocked = new HashSet<string>();
        bool hasWalked;
        public PausePanel pause;
        /// The places the creature has found (by name).
        public readonly HashSet<string> found = new HashSet<string>();
        float clock, nextPlaceCheck, nextBite;

        public const string SceneName = Gameplay.StageHandoff.CreatureScene;
        /// Extra DNA to spend on the new creature at the start, on top of what the fish had left.
        public const int StartBonusDna = 30;
        /// DNA for each fruit or berry, and each bite of meat.
        public const int FruitDna = 3, MeatDna = 5;
        /// How much each bite heals, how far the mouth reaches (times the creature's size), and the gap between berry bites.
        public const float FoodHeal = 0.12f, MouthReach = 0.6f, BerryGap = 0.6f;
        /// Typing this while walking adds a whole segment of XP (for testing). Players aren't told about it.
        public const string XpCode = "lvlup";
        /// Typing this while walking opens the designer's species maker (to make and change the wild creatures).
        public const string MakerCode = "sporklnd";

        void Start()
        {
            BuildWorld();
            BeginFromHandoff();
        }

        /// Straight after the fish stage's ending the fish is waiting in the hand-off; played on its own, the stage starts
        /// with a starter creature.
        public void BeginFromHandoff()
        {
            var (fish, fishDna) = Gameplay.StageHandoff.TakeFish();
            Begin(fish, fishDna);
        }

        public void BuildWorld()
        {
            Instance = this;
            CellAssets.part = partMaterial;
            CellAssets.glow = glowMaterial;
            Atmosphere(Camera.main);
            island = new GameObject("Island").AddComponent<Island>();
            island.Build(partMaterial, waterMaterial, groundMaterial);
            food = new GameObject("Food").AddComponent<LandFood>();
            food.Init(island);
            wild = new GameObject("Wildlife").AddComponent<Wildlife>();
            wild.Init(this);

            var go = new GameObject("Player creature");
            go.AddComponent<CreatureBody>();
            player = go.AddComponent<LandPlayer>();
            player.island = island;
            go.transform.SetPositionAndRotation(NestFront, Quaternion.LookRotation(Vector3.forward));
            var camera = Camera.main;
            cam = camera.GetComponent<LandCamera>();
            if (cam == null) cam = camera.gameObject.AddComponent<LandCamera>();
            player.cam = cam;
            design = CreatureDesign.Starter();
            player.Apply(design);
            cam.Init(camera, player.transform, island);
            hud = new GameObject("HUD").AddComponent<LandHud>();
            hud.Build();
            editor = new GameObject("Creature editor").AddComponent<CreatureEditor>();
            editor.Init(this);
            maker = new GameObject("Species maker").AddComponent<SpeciesMaker>();
            maker.Init(this);
            pause = new GameObject("Pause").AddComponent<PausePanel>();
            pause.Build();
            if (Keyboard.current != null) Keyboard.current.onTextInput += OnTyped;
            xp = 0;
            found.Clear();
            unlocked.Clear();
            hasWalked = false;
            mode = Mode.Walking;
            RefreshHud();
        }

        /// Just in front of the nest, facing up the beach.
        public static Vector3 NestFront
        {
            get
            {
                var p = Island.NestSpot + new Vector2(0f, 6f);
                return new Vector3(p.x, Island.Height(p.x, p.y), p.y);
            }
        }

        /// Daylight on land: a soft blue haze, light from the sky.
        public static void Atmosphere(Camera c)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 90f;
            RenderSettings.fogEndDistance = 330f;
            RenderSettings.fogColor = Island.Haze;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.7f, 0.78f, 0.9f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.55f, 0.6f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.26f, 0.3f);
            if (c != null)
            {
                c.clearFlags = CameraClearFlags.SolidColor;
                c.backgroundColor = Island.Sky;
            }
        }

        /// Starts the stage with the fish from the fish stage turned into a land creature (or the starter creature).
        public void Begin(FishDesign fish, int fishDna)
        {
            design = fish != null ? CreatureDesign.FromFish(fish) : CreatureDesign.Starter();
            dna = Mathf.Max(0, fishDna) + StartBonusDna;
            unlocked.Clear();
            foreach (var def in CreaturePartCatalog.All)
                if (def.starter || def.fromFish != null) unlocked.Add(def.id);
            foreach (var p in design.parts) unlocked.Add(p.id);
            foreach (var l in design.legs) unlocked.Add(l.footId);
            hasWalked = false;
            player.Apply(design);
            OpenEditor(true);
        }

        // ---------- The editor ----------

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

        public bool PointerOverUI => UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();

        /// Opens the creature editor. newCreature: the first time, straight after the fish stage.
        public void OpenEditor(bool newCreature = false)
        {
            mode = Mode.Editing;
            cam.follow = false;
            hud.Show(false);
            editor.Open(design, dna, unlocked, newCreature);
        }

        // ---------- The secret species maker ----------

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
            cam.follow = true;
            cam.Snap();
            mode = Mode.Walking;
        }

        /// The maker's New or Edit: the editor opens on that species, then the list comes back.
        public void EditSpecies(SpeciesEntry e, System.Action<SpeciesEntry> done)
        {
            maker.Show(false);
            editor.OpenForMaker(e, saved =>
            {
                done(saved);
                maker.Show(true);
            });
        }

        /// The editor's Walk!: the creature takes its new shape and stands at its nest.
        public void CloseEditor(CreatureDesign d, int dnaLeft)
        {
            dna = dnaLeft;
            hud.Show(true);
            StartWalking(d);
            if (!hasWalked)
            {
                hasWalked = true;
                hud.Toast(design.name + " has legs now! Walk with W and the mouse, Space to jump. Explore the island: eat, make friends or fight to grow your brain.", 9f);
            }
        }

        public void StartWalking(CreatureDesign d)
        {
            design = d;
            player.Apply(design);
            player.SetSize(Brain.SizeAt(xp));
            player.transform.SetPositionAndRotation(NestFront, Quaternion.LookRotation(Vector3.forward));
            cam.yaw = 0f;
            cam.follow = true;
            cam.Snap();
            mode = Mode.Walking;
            RefreshHud();
        }

        public void RefreshHud()
        {
            hud.SetDna(dna);
            hud.SetXp(xp);
            hud.SetHealth(player.health);
            hud.SetStamina(player.stamina, player.tired);
        }

        // ---------- XP and the brain ----------

        /// Fired when a brain segment fills (with the new number of full segments).
        public System.Action<int> OnBrainUp;
        /// Fired when the whole bar is full.
        public System.Action OnBrainFull;

        /// Adds XP for something the creature did (why: shown in the little pop-up). Fills segments as it goes.
        public void AddXp(int amount, string why = null)
        {
            if (amount <= 0 || Brain.Full(xp)) return;
            int before = Brain.LevelOf(xp);
            xp = Mathf.Min(Brain.Total, xp + amount);
            int now = Brain.LevelOf(xp);
            hud.Pop("+" + amount + " XP" + (string.IsNullOrEmpty(why) ? "" : "  " + why));
            hud.SetXp(xp);
            if (now > before)
            {
                player.SetSize(Brain.SizeAt(xp));
                hud.Toast(now >= Brain.Segments ? "Your brain is full! " + design.name + " is getting clever." : "Your brain grew! (" + now + " of " + Brain.Segments + ")");
                OnBrainUp?.Invoke(now);
                if (now >= Brain.Segments) OnBrainFull?.Invoke();
            }
        }

        /// Walking into a new place (a lake, the hilltop, each area) the first time gives XP.
        void CheckPlaces()
        {
            var p = player.transform.position;
            foreach (var (name, at, radius) in island.places)
            {
                if (found.Contains(name)) continue;
                if (new Vector2(p.x - at.x, p.z - at.z).magnitude > radius) continue;
                found.Add(name);
                if (found.Count > 1 || name != "the purple beach") hud.Toast("You found " + name + "!", 4f);
                AddXp(Brain.PlaceXp, "new place");
            }
        }

        // ---------- Eating ----------

        /// The food the creature can eat or shake right here, as a hint ("Left click: shake the tree").
        string Hint()
        {
            var near = wild.InReach(player, 1.5f);
            if (near != null) return "Left click: fight the " + near.Name + (near.Giant ? " (a giant!)" : "");
            var s = player.stats;
            var mouth = player.body.MouthPoint;
            float reach = MouthReach * player.size;
            if (s.CanEatPlants && food.BushInReach(mouth, reach) != null) return "Walk into the bush to eat its berries";
            var tree = food.TreeInReach(player.transform.position, player.Radius);
            if (tree != null && tree.ripe)
            {
                if (s.grab && s.CanEatPlants) return "Left click: pick a fruit";
                return s.CanEatPlants ? "Left click: shake the tree" : "Left click: shake the tree (you can't eat fruit)";
            }
            return null;
        }

        /// Shaking a tree (left click next to its trunk), and eating whatever food the mouth touches.
        /// Picking a fruit with arms: the tree, how far through the reach it is, and whether the fruit has been taken yet.
        LandFood.FruitTree picking;
        float pickClock;
        bool picked;
        /// How long one pick takes: reach up, take the fruit at the top, bring it down to the mouth.
        public const float PickTime = 0.8f;
        public bool Picking => picking != null;

        void StepPicking(float dt)
        {
            if (picking == null) { player.body.armReach = Mathf.MoveTowards(player.body.armReach, 0f, dt * 4f); return; }
            pickClock += dt;
            float k = Mathf.Clamp01(pickClock / PickTime);
            player.body.armReach = Mathf.Sin(k * Mathf.PI);
            if (!picked && k >= 0.5f)
            {
                picked = true;
                if (food.Pick(picking)) Ate(FruitDna);
            }
            if (k >= 1f) picking = null;
        }

        void StepEating()
        {
            var s = player.stats;
            var foe = player.bitePressed ? wild.InReach(player, 0f, fighting) : null;
            if (foe != null) { player.bitePressed = false; Attack(foe); }
            if (player.bitePressed)
            {
                player.bitePressed = false;
                var tree = food.TreeInReach(player.transform.position, player.Radius);
                if (tree != null && tree.ripe && s.grab && s.CanEatPlants)
                {
                    // Arms: reach up and pick one.
                    if (picking == null) { picking = tree; pickClock = 0f; picked = false; }
                }
                else if (tree != null && food.Shake(tree) > 0)
                {
                    player.body.MouthVisual?.Act(player.clock);
                    if (!s.CanEatPlants) hud.Toast("Fruit fell, but your mouth only eats meat.", 3f);
                }
            }
            var mouth = player.body.MouthPoint;
            float reach = MouthReach * player.size;
            var f = food.Reachable(mouth, reach, s.CanEatPlants, s.CanEatMeat);
            if (f != null)
            {
                food.Eat(f);
                Ate(f.kind == LandFoodKind.Meat ? MeatDna : FruitDna);
                return;
            }
            if (s.CanEatPlants && clock >= nextBite)
            {
                var bush = food.BushInReach(mouth, reach);
                if (bush != null && food.EatBerry(bush))
                {
                    nextBite = clock + BerryGap;
                    Ate(FruitDna);
                }
            }
        }

        public int eaten;

        void Ate(int gotDna)
        {
            eaten++;
            dna += gotDna;
            player.Heal(FoodHeal);
            player.body.MouthVisual?.Act(player.clock);
            hud.SetDna(dna);
            AddXp(Brain.EatXp, "food");
        }

        // ---------- Fighting ----------

        /// The creature being fought (shown in the target bar), and until when it stays shown.
        public WildCreature fighting;
        float fightingUntil, nextAttack;
        public int deaths;
        /// How often the player can attack, and how long the target bar stays after the last hit.
        public const float AttackGap = 0.45f, TargetShowTime = 6f;
        /// A tenth of the DNA is lost when the creature is beaten.
        public const float DeathDnaLoss = 0.1f;

        /// The player's best attack right now: bite, claw or tail club, or a horn charge while sprinting.
        public float AttackPower
        {
            get
            {
                var s = player.stats;
                float a = Mathf.Max(s.bite, Mathf.Max(s.claw, s.club));
                if (player.Sprinting) a = Mathf.Max(a, s.charge * 1.3f);
                return a * Mathf.Lerp(1f, player.size, 0.6f);
            }
        }

        /// Left click on a creature in reach: hit it with the best attack (spikes on it hurt the biter).
        public bool Attack(WildCreature w)
        {
            if (w == null || !w.Awake || clock < nextAttack) return false;
            nextAttack = clock + AttackGap;
            player.body.MouthVisual?.Act(player.clock);
            wild.Hit(w, AttackPower);
            if (w.stats.spikes > 0f && player.stats.bite >= Mathf.Max(player.stats.claw, player.stats.club)) HurtPlayer(0.03f * w.stats.spikes);
            fighting = w;
            fightingUntil = clock + TargetShowTime;
            return true;
        }

        /// A wild creature bites the player (the player's back spikes hurt it back).
        public void WildHitsPlayer(WildCreature w)
        {
            HurtPlayer(w.Damage);
            if (player.stats.spikes > 0f && w.Awake) wild.Hit(w, 0.4f * player.stats.spikes);
            fighting = w;
            fightingUntil = clock + TargetShowTime;
        }

        void HurtPlayer(float amount)
        {
            if (player.health <= 0f) return;
            player.Hurt(amount);
            hud.Hurt();
            hud.SetHealth(player.health);
            if (player.health <= 0f) Die();
        }

        /// Beaten: wake at the nest with full health, a tenth of the DNA lost.
        public void Die()
        {
            deaths++;
            int lost = Mathf.CeilToInt(dna * DeathDnaLoss);
            dna -= lost;
            wild.CalmDown();
            player.Heal(1f);
            player.velocity = Vector3.zero; player.vy = 0f; player.grounded = true; player.walkTo = null;
            player.transform.SetPositionAndRotation(NestFront, Quaternion.LookRotation(Vector3.forward));
            cam.yaw = 0f;
            cam.Snap();
            fighting = null;
            RefreshHud();
            hud.Toast(design.name + " was beaten and woke up at the nest." + (lost > 0 ? " Lost " + lost + " DNA." : ""), 5f);
        }

        void StepFighting()
        {
            if (fighting != null && (clock > fightingUntil || fighting.gone || !fighting.gameObject.activeSelf)) fighting = null;
            if (fighting == null) hud.SetTarget(null, 0f);
            else hud.SetTarget(fighting.Name + (fighting.state == WildCreature.State.Beaten ? "  (beaten)" : ""), fighting.health / fighting.maxHealth);
        }

        /// A creature was beaten: XP the first time each one is, and a part when its whole species is beaten.
        public void BeatCreature(WildCreature w, bool first, bool wholeSpecies)
        {
            if (first) AddXp(Brain.BeatXp, "beat a " + w.Name);
            if (wholeSpecies)
            {
                AddXp(Brain.SpeciesBeatXp, "species beaten");
                hud.Toast("You beat the whole " + w.Name + " species! Its nest is empty now." + FoundPartText(), 6f);
            }
        }

        public void BeatGiant(WildCreature w)
        {
            AddXp(Brain.GiantXp, "giant beaten");
            hud.Toast("You beat the giant " + w.Name + "!" + FoundPartText(), 6f);
        }

        /// Finds a random part not found yet (unlocks it), and says so. Empty if every part is found already.
        string FoundPartText()
        {
            var def = FindPart();
            return def == null ? "" : " You found a new part: " + def.name + "!";
        }

        public CreaturePartDef FindPart(System.Random rnd = null)
        {
            var left = new List<CreaturePartDef>();
            foreach (var d in CreaturePartCatalog.All) if (!d.devOnly && !unlocked.Contains(d.id)) left.Add(d);
            if (left.Count == 0) return null;
            rnd = rnd ?? new System.Random((int)(clock * 1000f) + xp);
            var pick = left[rnd.Next(left.Count)];
            unlocked.Add(pick.id);
            return pick;
        }

        public bool Paused => pause != null && pause.IsOpen;

        public void Step(float dt)
        {
            if (Paused) return;
            clock += dt;
            food.Step(dt, cam.Cam);
            hud.Step(dt);
            if (mode == Mode.Walking)
            {
                StepPicking(dt);
                player.Step(dt);
                wild.Step(dt, player, cam.Cam);
                cam.Step(dt);
                StepFighting();
                StepEating();
                hud.SetHint(Hint());
                if (clock >= nextPlaceCheck) { nextPlaceCheck = clock + 0.5f; CheckPlaces(); }
                hud.SetHealth(player.health);
                hud.SetStamina(player.stamina, player.tired);
                hud.StepStamina(player.Sprinting, dt);
            }
        }

        string typed = "";

        /// Types a letter as if on the keyboard (for the checks).
        public void TypeForCheck(char ch) => OnTyped(ch);

        void OnTyped(char ch)
        {
            if (mode != Mode.Walking || Paused) return;
            typed += char.ToLowerInvariant(ch);
            if (typed.Length > 16) typed = typed.Substring(typed.Length - 16);
            if (typed.EndsWith(XpCode))
            {
                typed = "";
                AddXp(Brain.PerSegment - Brain.IntoSegment(xp), "lvlup");
            }
            else if (typed.EndsWith(MakerCode))
            {
                typed = "";
                OpenMaker();
            }
        }

        void OnDestroy()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput -= OnTyped;
            MainMenu.FreeMouse();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (pause.IsOpen) pause.Escape();
                else if (mode == Mode.Walking) pause.Open();
            }
            // The mouse turns the creature while walking, so the pointer is hidden and held; it shows in pointer mode (Tab) and menus.
            bool locked = mode == Mode.Walking && !Paused && !player.pointerMode && Application.isFocused;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
            if (mode == Mode.Walking && !Paused) player.ReadInput();
            Step(Time.deltaTime);
        }
    }
}

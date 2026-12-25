using System.Collections;
using System.Collections.Generic;
using Spork.Cell;
using Spork.Menu;
using Spork.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Spork.Gameplay
{
    /// Sets up and runs the cell stage: the ocean, the player's cell, food, the top bar and the cell editor.
    /// The progress bar is split into zones; filling each section makes the cell swim up into the next one.
    public class CellStageGame : MonoBehaviour
    {
        public enum Mode { Swimming, Editing, Transition, Advanced }

        [Header("Food (designer drawings)")]
        public Material seaweedMaterial;
        public Material meatMaterial;

        [Header("Cell")]
        public Material bodyMaterial;
        public Material nucleusMaterial;
        public Material partMaterial;
        public Material glowMaterial;

        [Header("Ocean")]
        public Material blobMaterial;

        [Header("Obstacles (designer drawings)")]
        public Material bubbleMaterial;
        public Material snowflakeMaterial;
        public Material stoneMaterial;
        public Material shellMaterial;

        [Header("Opening cutscene (designer drawings)")]
        public Material planetMaterial;
        public Material menuFlatMaterial;
        public Material asteroidMaterial;
        public Material[] pieceMaterials;
        /// Where each piece sits in the whole asteroid (from -0.5 to 0.5 across its picture): they break apart from there.
        public Vector2[] pieceCentres;
        /// The glowing cracks on the asteroid, drawn along the seams between its pieces.
        public Texture2D crackTexture;

        [Header("Cell editor pictures (one per part, named by part id)")]
        public Texture2D[] partIcons;

        [Header("Balance")]
        public int startingDna = 25;
        public int plantDna = 4, meatDna = 6;
        [Tooltip("How much bigger the cell gets in each new zone.")]
        public float growthPerZone = 0.18f;

        public static CellStageGame Instance { get; private set; }

        public Mode mode;
        public CellDesign design;
        public int dna;
        public float progress;
        public int zone;

        public PlayerCell player;
        public CellCamera cam;
        public FoodSpawner food;
        public Decor decor;
        public Hud hud;
        public CellEditor editor;
        public CreatureSpawner creatures;
        public CreatureMaker maker;
        public ObstacleField obstacles;
        public CurrentField currents;
        public RenderDistance renderDistance;
        public CellSounds sounds;
        /// The creature creator's music: plays while the creator is open.
        public CreatorMusic creatorMusic;
        /// The background music for swimming about: "Tiny explorer with bells".
        public CreatorMusic cellMusic;
        public Courtship courtship;
        public PoisonTrail poison;
        public SparkShocks shocks;
        public PartDrops drops;
        public AsteroidChunks chunks;
        public AsteroidCutscene cutscene;
        public PausePanel pause;
        public readonly AutoSave autoSave = new AutoSave();

        /// Typing this while swimming opens the creature maker. Players aren't told about it.
        public const string MakerCode = "sporkdv";
        /// Typing this while swimming fills the bar to the next zone, so the cell swims up (for testing).
        public const string LevelUpCode = "lvlup";
        public const int LevelUpDna = 25;
        /// Typing this while swimming takes the cell straight back down to the zone before, with no swim animation (for testing).
        public const string LevelDownCode = "lvld";
        /// Typing this while swimming skips straight to the fish stage with the cell as it is now (for testing).
        public const string FishCode = "gofish";

        /// Hunters leave the player alone until this time (a few seconds after starting or coming back).
        public float safeUntil;
        public const float SafeTime = 6f;

        bool readyAnnounced;
        string typed = "";
        Dictionary<string, Texture2D> icons;

        void Start()
        {
            var saved = SaveGame.TakePending(MainMenu.GameScene);
            if (saved != null) { if (player == null) BuildWorld(); LoadSave(saved); }
            else Begin(MainMenu.TakeNewGameRequest());
        }

        /// Save (pause menu): writes the cell, DNA, the bar, the zone and the unlocked parts.
        public bool Save() => SaveGame.Write(new SaveData
        {
            stage = MainMenu.GameScene, cell = design.Clone(), dna = dna, progress = progress, zone = zone,
            unlocked = new List<string>(unlocked)
        });

        /// Continue: carries on from a save, swimming in the middle of the zone it was saved in.
        public void LoadSave(SaveData s)
        {
            design = s.cell ?? CellDesign.Starter();
            dna = s.dna;
            progress = s.progress;
            unlocked = new HashSet<string>(StartingParts);
            if (s.unlocked != null) unlocked.UnionWith(s.unlocked);
            readyAnnounced = progress >= 1f;
            player.Apply(design);
            creatures.UpdateKin();
            player.Heal();
            EnterZone(Mathf.Clamp(s.zone, 0, Zones.All.Length - 1));
            cam.follow = true;
            mode = Mode.Swimming;
            safeUntil = Time.time + SafeTime;
            hud.Show(true);
            ApplySight(true);
            hud.Refresh();
            hud.Toast("Welcome back! " + design.name + " carries on where you saved.");
        }

        /// Starts the cell stage. Opened by New Game on the main menu (intro), the asteroid cutscene plays first;
        /// opened straight from the editor, it goes right to the new-game screen.
        public void Begin(bool intro)
        {
            if (player == null) BuildWorld();
            if (intro && planetMaterial != null) PlayIntro();
            else StartNewGame();
        }

        /// Plays the asteroid cutscene, then opens the new-game screen.
        public void PlayIntro()
        {
            mode = Mode.Transition;
            hud.Show(false);
            cam.follow = false;
            cutscene = new GameObject("Asteroid cutscene").AddComponent<AsteroidCutscene>();
            cutscene.Init(this, () =>
            {
                cutscene = null;
                StartNewGame();
            });
        }

        /// DNA the player gets to spend on their first cell on the new-game screen. It doesn't carry over into the game.
        public const int CreationDna = 50;

        /// Opens the new-game screen: the player names and builds their first cell before swimming.
        public void StartNewGame()
        {
            mode = Mode.Editing;
            hud.Show(false);
            cam.follow = false;
            // A new cell starts as a bare body: the player gives it every part themselves.
            editor.OpenNewGame(new CellDesign(), CreationDna);
        }

        /// Parts the player can use from the start. Every other part is locked until it is found.
        public static readonly string[] StartingParts = { "sieve", "jaw", "eye", "eye_brown", "flagellum" };

        /// Parts the player has unlocked so far (the creature maker ignores this and offers everything).
        public HashSet<string> unlocked = new HashSet<string>(StartingParts);

        public bool IsUnlocked(string partId) => unlocked.Contains(partId);

        /// Unlocks a part for the cell editor. Returns false if it was already unlocked.
        public bool Unlock(string partId)
        {
            if (PartCatalog.Get(partId) == null || !unlocked.Add(partId)) return false;
            if (editor != null) editor.Refresh();
            return true;
        }

        /// The player pressed Swim! on the new-game screen: their cell starts in the middle of the first zone.
        public void FinishNewGame(CellDesign made)
        {
            design = made;
            dna = startingDna;
            player.Apply(design);
            creatures.UpdateKin();
            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.LookRotation(Vector3.ProjectOnPlane(cam.Cam.transform.up, Vector3.up).normalized));
            player.Heal();
            Decor.Atmosphere(cam.Cam, zone);
            cam.follow = true;
            cam.Snap();
            mode = Mode.Swimming;
            safeUntil = Time.time + SafeTime;
            hud.Show(true);
            ApplySight(true);
            hud.Refresh();
            hud.Toast(player.stats.sight > 0f
                ? design.name + " is ready! Swim with WASD or by holding the mouse."
                : design.name + " has no eyes, so it can't see. Press E to add an eye.");
        }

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

        public void BuildWorld()
        {
            Instance = this;
            CellAssets.body = bodyMaterial;
            CellAssets.nucleus = nucleusMaterial;
            CellAssets.part = partMaterial;
            CellAssets.glow = glowMaterial;

            dna = startingDna;
            progress = 0f;
            unlocked = new HashSet<string>(StartingParts);
            zone = 0;
            design = CellDesign.Starter();
            var pc = new GameObject("Player cell");
            pc.AddComponent<CellBody>();
            player = pc.AddComponent<PlayerCell>();
            player.Apply(design);

            var camera = Camera.main;
            Decor.Atmosphere(camera, zone);
            decor = new GameObject("Ocean").AddComponent<Decor>();
            // A wider patch of drifting shapes, since the camera sees more of the pool now.
            decor.Build(blobMaterial, glowMaterial, player.transform, 62f, 84, 620);
            Finish.On(camera, Finish.Kind.Cells);

            cam = camera.GetComponent<CellCamera>();
            if (cam == null) cam = camera.gameObject.AddComponent<CellCamera>();
            cam.Init(camera, player.transform);
            cam.sight = player.stats.sight;

            sounds = new GameObject("Sounds").AddComponent<CellSounds>();
            sounds.Build();
            // It plays on through growing and being eaten, and fades out for the creator and the opening cutscene.
            cellMusic = new GameObject("Cell music").AddComponent<CreatorMusic>();
            cellMusic.Build(MenuSounds.CellTuneName, MenuSounds.CellMusicBase);
            cellMusic.isOpen = () => mode != Mode.Editing && cutscene == null;
            creatorMusic = new GameObject("Creator music").AddComponent<CreatorMusic>();
            creatorMusic.Build();
            creatorMusic.isOpen = () => mode == Mode.Editing && editor != null && editor.IsOpen;

            food = new GameObject("Food").AddComponent<FoodSpawner>();
            food.Init(seaweedMaterial, meatMaterial, player.transform);

            obstacles = new GameObject("Obstacles").AddComponent<ObstacleField>();
            obstacles.Init(this, bubbleMaterial, snowflakeMaterial, stoneMaterial, shellMaterial);

            currents = new GameObject("Currents").AddComponent<CurrentField>();
            currents.Init(this, obstacles.BitMaterial);

            hud = new GameObject("HUD").AddComponent<Hud>();
            hud.Build(this);

            editor = new GameObject("Cell editor").AddComponent<CellEditor>();
            editor.Init(this);

            creatures = new GameObject("Creatures").AddComponent<CreatureSpawner>();
            creatures.Init(this);
            maker = new GameObject("Creature maker").AddComponent<CreatureMaker>();
            maker.Init(this);
            courtship = new GameObject("Courtship").AddComponent<Courtship>();
            courtship.Init(this);
            poison = new GameObject("Poison").AddComponent<PoisonTrail>();
            poison.Init(this);
            shocks = new GameObject("Spark shocks").AddComponent<SparkShocks>();
            shocks.Init(this);
            drops = new GameObject("Part drops").AddComponent<PartDrops>();
            drops.Init(this);
            chunks = new GameObject("Asteroid chunks").AddComponent<AsteroidChunks>();
            chunks.Init(this);
            renderDistance = new GameObject("Render distance").AddComponent<RenderDistance>();
            renderDistance.Init(this);
            pause = new GameObject("Pause").AddComponent<PausePanel>();
            pause.Build();
            pause.onSave = Save;
            if (Keyboard.current != null) Keyboard.current.onTextInput += OnTyped;

            mode = Mode.Swimming;
            safeUntil = Time.time + SafeTime;
            ApplySight(true);
            hud.Refresh();
        }

        public bool PointerOverUI => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        void ApplySight(bool instant)
        {
            cam.sight = player.stats.sight;
            hud.SetBlind(player.stats.sight <= 0f, instant);
        }

        public void Eat(FoodItem f)
        {
            f.Eat(player.transform);
            bool plant = f.kind == FoodKind.Plant;
            player.HealBit(FoodHeal);
            sounds.Blub();
            Gain(plant ? plantDna : meatDna, OneFood(progress));
        }

        /// The player swallowed a small creature whole: it counts as eating one piece of meat, and leaves nothing behind.
        public void SwallowCreature(CreatureCell c)
        {
            // A part the player hasn't got is left behind, glowing gold.
            if (drops != null) drops.FromCreature(c);
            creatures.Remove(c);
            player.HealBit(FoodHeal);
            sounds.Blub();
            Gain(meatDna, OneFood(progress));
        }

        /// A creature ran out of health: it breaks into meat (more for bigger ones) and comes back later.
        public void CreatureDied(CreatureCell c)
        {
            if (drops != null) drops.FromCreature(c);
            int pieces = c.entry.size == CreatureSize.Big ? 4 : c.entry.size == CreatureSize.Normal ? 2 : 1;
            DropMeat(c.transform.position, pieces, c.Scale);
            creatures.Remove(c);
        }

        void DropMeat(Vector3 at, int pieces, float spread)
        {
            for (int i = 0; i < pieces; i++)
            {
                var off = Random.insideUnitCircle * (0.6f + spread * 0.6f);
                food.Drop(at + new Vector3(off.x, 0f, off.y));
            }
        }

        /// The player's cell was eaten: it comes back somewhere quiet with full health, keeping DNA and progress.
        public void PlayerDied()
        {
            if (mode == Mode.Swimming) StartCoroutine(Respawn());
        }

        /// How long the dead cell shows belly up before it comes back (the fade takes the last 0.8 s), and how long the roll takes.
        public const float DeathTime = 2.2f, RollTime = 0.7f;

        /// How far the dead cell has rolled onto its back at time t, in degrees: an eased half turn that then holds.
        public static float BellyUpRoll(float t)
        {
            float k = Mathf.Clamp01(t / RollTime);
            return 180f * k * k * (3f - 2f * k);
        }

        IEnumerator Respawn()
        {
            mode = Mode.Transition;
            if (courtship != null) courtship.Cancel();
            var dark = new Color(0.25f, 0f, 0.02f);
            // The cell rolls over belly up and lies still, then the screen fades.
            var upright = player.transform.rotation;
            player.body.wiggle = false;
            for (float t = 0f; t < DeathTime; t += Time.deltaTime)
            {
                player.transform.rotation = upright * Quaternion.Euler(0f, 0f, BellyUpRoll(t));
                hud.SetFade(dark, Mathf.InverseLerp(DeathTime - 0.8f, DeathTime, t));
                yield return null;
            }
            player.transform.rotation = upright * Quaternion.Euler(0f, 0f, 180f);
            hud.SetFade(dark, 1f);
            player.transform.rotation = Quaternion.LookRotation(upright * Vector3.forward, Vector3.up);
            player.body.wiggle = true;
            Vector3 best = Vector3.zero;
            float bestD = -1f;
            for (int i = 0; i < 25; i++)
            {
                var c = Random.insideUnitCircle * (PlayerCell.ArenaRadius - 4f);
                var p = new Vector3(c.x, 0f, c.y);
                float near = float.MaxValue;
                foreach (var cr in creatures.creatures)
                    if (cr != null && cr.stats.CanEatMeat) near = Mathf.Min(near, (cr.transform.position - p).magnitude);
                if (near > bestD)
                {
                    bestD = near;
                    best = p;
                }
            }
            player.transform.position = best;
            player.Heal();
            cam.Snap();
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                hud.SetFade(dark, 1f - t / 0.8f);
                yield return null;
            }
            hud.SetFade(dark, 0f);
            mode = Mode.Swimming;
            safeUntil = Time.time + SafeTime;
            hud.Toast("Your cell was eaten! It starts again somewhere quieter.");
        }

        /// Each piece of food (or a swallowed cell) heals this share of the health bar: two bites of food undo one hit.
        public const float FoodHeal = 0.125f;

        /// How much food fills each part of the bar (each zone is one part). Seaweed, meat and swallowed cells all count as one.
        public static readonly int[] FoodToRise = { 10, 15, 15, 20 };

        /// Where the bar gets to from here after eating one more food. It counts in whole foods, so each part takes exactly its number.
        public static float OneFood(float progress)
        {
            if (progress >= 1f) return 1f;
            int parts = Zones.All.Length, z = Zones.At(progress), need = FoodToRise[z];
            int eaten = Mathf.RoundToInt((progress * parts - z) * need) + 1;
            return eaten >= need ? (z + 1f) / parts : (z + eaten / (float)need) / parts;
        }

        /// Adds DNA and moves the bar up to a new place (never back down).
        void Gain(int gain, float to)
        {
            dna += gain;
            progress = Mathf.Min(1f, Mathf.Max(progress, to));
            hud.Refresh();
            if (gain > 0) hud.Pop("+" + gain + " DNA");

            int next = Zones.At(progress);
            if (next > zone && mode == Mode.Swimming) StartCoroutine(SwimUp(next));
            else if (progress >= 1f && !readyAnnounced)
            {
                readyAnnounced = true;
                hud.Toast("Your cell is ready to leave the pool. Press the ! button.");
            }
        }

        /// How long the whole swim-up takes, from the first look around to swimming again in the new zone.
        public const float SwimUpTime = 4f;
        /// How far the cell turns its head each way while it looks around, in degrees.
        public const float LookAngle = 55f;
        // The swim-up, step by step: look left, look right (and back to the middle), rise toward the light
        // while the screen washes over, then the new zone fades in.
        const float LookLeftEnd = 0.8f, LookRightEnd = 1.9f, RiseEnd = 3.1f;

        /// Where the cell is in the swim-up at time t: how far it has turned (negative is left), how high it has
        /// risen, how much it tips up toward the light, how washed-over the screen is, and whether the new zone is in.
        public static (float turn, float rise, float tip, float wash, bool arrived) SwimUpPose(float t)
        {
            float S(float a, float b) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));
            float turn;
            if (t < LookLeftEnd) turn = -LookAngle * S(0f, LookLeftEnd);
            else if (t < LookLeftEnd + (LookRightEnd - LookLeftEnd) * 0.6f) turn = Mathf.Lerp(-LookAngle, LookAngle, S(LookLeftEnd, LookLeftEnd + (LookRightEnd - LookLeftEnd) * 0.6f));
            else turn = LookAngle * (1f - S(LookLeftEnd + (LookRightEnd - LookLeftEnd) * 0.6f, LookRightEnd));
            float k = Mathf.InverseLerp(LookRightEnd, RiseEnd, t);
            float rise = k * k * 9f;
            // It rises flat and facing forward: no tipping toward the light (from above that looked like a turn).
            const float tip = 0f;
            float wash = t < RiseEnd ? Mathf.InverseLerp(LookRightEnd + 0.4f, RiseEnd, t) : 1f - Mathf.InverseLerp(RiseEnd, SwimUpTime, t);
            return (turn, t < RiseEnd ? rise : 0f, tip, wash, t >= RiseEnd);
        }

        /// The cell looks left, then right, then rises toward the light; the screen washes over and it comes out
        /// bigger, in the middle of the next zone's water. Takes SwimUpTime seconds.
        IEnumerator SwimUp(int next)
        {
            mode = Mode.Transition;
            if (courtship != null) courtship.Cancel();
            var z = Zones.All[next];
            var flash = Color.Lerp(z.sky, Color.white, 0.4f);
            var start = player.transform.position;
            var startRot = player.transform.rotation;
            bool arrived = false;
            // Its tail still paddles, but the body holds steady (no swimming wiggle) so it only turns when it looks around.
            player.body.wiggle = false;
            for (float t = 0f; t < SwimUpTime; t += Time.deltaTime)
            {
                var pose = SwimUpPose(t);
                if (pose.arrived && !arrived)
                {
                    arrived = true;
                    EnterZone(next);
                }
                if (!arrived)
                {
                    player.transform.position = start + Vector3.up * pose.rise;
                    player.transform.rotation = startRot * Quaternion.Euler(0f, pose.turn, 0f);
                    // Paddling gently while it looks around, hard as it rises.
                    player.body.swim = pose.rise > 0f ? 1f : 0.3f;
                }
                hud.SetFade(flash, pose.wash);
                yield return null;
            }
            if (!arrived) EnterZone(next);
            player.body.wiggle = true;
            hud.SetFade(flash, 0f);
            mode = Mode.Swimming;
            safeUntil = Time.time + SafeTime;
            hud.Toast("You swam up into the " + z.name + ".");
            if (progress >= 1f && !readyAnnounced)
            {
                readyAnnounced = true;
                hud.Toast("You swam up into the " + z.name + ". Your cell is ready: press the ! button.");
            }
        }

        /// Switches to the next zone: new colours, a bigger cell in the middle of the pool facing up the screen,
        /// and fresh food, obstacles and creatures laid out around it.
        void EnterZone(int next)
        {
            zone = next;
            Decor.Atmosphere(cam.Cam, zone);
            decor.ApplyZone(zone);
            float size = 1f + growthPerZone * zone;
            player.transform.localScale = Vector3.one * size;
            cam.grow = size;
            var up = Vector3.ProjectOnPlane(cam.Cam.transform.forward + cam.Cam.transform.up, Vector3.up).normalized;
            player.transform.SetPositionAndRotation(Vector3.zero, Quaternion.LookRotation(up, Vector3.up));
            food.ScatterAll();
            obstacles.Scatter();
            currents.Scatter();
            creatures.Rebuild();
            poison.Clear();
            if (shocks != null) shocks.Clear();
            drops.Clear();
            chunks.NewPool();
            cam.Snap();
            hud.Refresh();
            // From the last pool it goes on to the sea: that is worked out by the time the cell is ready to leave.
            if (zone == Zones.All.Length - 1) FishStage.BayShapes.Prepare();
        }

        /// Call Mate (the button or E): the cell sings out, and a mate comes to lay an egg, which leads into the cell editor.
        public void CallMate()
        {
            if (mode != Mode.Swimming) return;
            if (courtship != null && courtship.Active) { hud.Toast("Your mate is already on the way."); return; }
            if (courtship != null) courtship.Call();
        }

        /// Opens the cell editor straight away (while swimming).
        public void OpenEditor()
        {
            if (mode != Mode.Swimming) return;
            EnterEditor();
        }

        /// Opens the cell editor from any mode (the mating sequence ends here).
        public void EnterEditor()
        {
            mode = Mode.Editing;
            hud.Show(false);
            cam.follow = false;
            editor.Open(design, dna);
        }

        public void CloseEditor(CellDesign newDesign, int newDna)
        {
            design = newDesign;
            dna = newDna;
            player.Apply(design);
            // Leaving the editor (after mating) heals the cell fully.
            player.Heal();
            creatures.UpdateKin();
            Decor.Atmosphere(cam.Cam, zone);
            cam.follow = true;
            cam.Snap();
            mode = Mode.Swimming;
            hud.Show(true);
            ApplySight(false);
            hud.Refresh();
            if (courtship != null) courtship.Hatch();
            autoSave.Soon();
            if (player.stats.sight <= 0f) hud.Toast("Your cell has no eyes, so it can't see. Add an eye in the cell editor.");
        }

        public void Advance()
        {
            if (mode != Mode.Swimming || progress < 1f) return;
            mode = Mode.Advanced;
            // The cell leaves the pool: it goes on to the fish stage, which turns it into a fish.
            StageHandoff.Store(design, dna);
            hud.ShowAdvance(true);
            if (Application.isPlaying) StartCoroutine(LeavePool());
        }

        /// Leaves for the fish stage straight away, whatever the bar says.
        public void SkipToFish()
        {
            if (mode != Mode.Swimming) return;
            progress = 1f;
            Advance();
        }

        /// How long the fade to the fish stage takes after ! is pressed.
        public const float LeaveTime = 0.8f;

        IEnumerator LeavePool()
        {
            MainMenu.Fetch(StageHandoff.FishScene);
            for (float t = 0f; t < LeaveTime; t += Time.unscaledDeltaTime)
            {
                hud.SetFade(new Color(0.06f, 0.3f, 0.38f), t / LeaveTime);
                yield return null;
            }
            MainMenu.Load(StageHandoff.FishScene);
        }

        public void KeepSwimming()
        {
            mode = Mode.Swimming;
            hud.ShowAdvance(false);
        }

        // ---------- Creature maker (designer only) ----------

        /// True while the pause panel is open.
        public bool Paused => pause != null && pause.IsOpen;

        /// Esc while swimming opens the pause panel; Esc again closes it (or its settings).
        public void PressEscape()
        {
            if (pause == null) return;
            if (pause.IsOpen) pause.Escape();
            else if (mode == Mode.Swimming) pause.Open();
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
            else if (typed.EndsWith(LevelUpCode))
            {
                typed = "";
                LevelUp();
            }
            else if (typed.EndsWith(FishCode))
            {
                typed = "";
                SkipToFish();
            }
            else if (typed.EndsWith(LevelDownCode))
            {
                typed = "";
                LevelDown();
            }
        }

        /// Goes straight back to the start of the zone before (nothing happens in the first zone). No swim animation:
        /// the cell is simply in the lower zone, keeping its DNA, with the bar at the start of that zone.
        public void LevelDown()
        {
            if (mode != Mode.Swimming || zone <= 0) return;
            int prev = zone - 1;
            progress = prev / (float)Zones.All.Length;
            readyAnnounced = false;
            // A mate on its way was in the other zone's water.
            if (courtship != null) courtship.Cancel();
            EnterZone(prev);
        }

        /// Jumps the bar to the start of the next zone and swims up into it (the last zone just fills the bar).
        public void LevelUp()
        {
            if (mode != Mode.Swimming) return;
            int next = Mathf.Min(zone + 1, Zones.All.Length);
            float target = next >= Zones.All.Length ? 1f : next / (float)Zones.All.Length;
            Gain(LevelUpDna, target);
        }

        public void OpenMaker()
        {
            if (mode != Mode.Swimming) return;
            mode = Mode.Editing;
            hud.Show(false);
            maker.Show(true);
        }

        public void CloseMaker()
        {
            maker.Show(false);
            creatures.Rebuild();
            mode = Mode.Swimming;
            hud.Show(true);
            hud.Refresh();
        }

        /// The creature maker asks to edit a creature in the body editor.
        public void EditCreature(CreatureEntry e, System.Action<CreatureEntry> done)
        {
            maker.Show(false);
            cam.follow = false;
            editor.OpenForCreature(e, saved =>
            {
                Decor.Atmosphere(cam.Cam, zone);
                cam.follow = true;
                cam.Snap();
                done(saved);
                maker.Show(true);
            });
        }

        /// Saves the game by itself now and then, while swimming.
        public void StepAutoSave(float dt)
        {
            if (mode == Mode.Swimming && autoSave.Step(dt, Save)) hud.Pop("Game saved");
        }

        void OnApplicationQuit()
        {
            if (AutoSave.On && mode == Mode.Swimming) Save();
        }

        void OnDestroy()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput -= OnTyped;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) PressEscape();
            if (Paused) return;
            StepAutoSave(Time.deltaTime);
            if (mode == Mode.Swimming && kb.eKey.wasPressedThisFrame) CallMate();
        }
    }
}

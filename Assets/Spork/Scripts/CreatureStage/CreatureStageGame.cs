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
        /// The creatures' skin (each creature gets a copy in its own colours).
        public Material skinMaterial;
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
        public BonePiles bones;
        public LandMating mating;
        public HilltopEnding ending;
        public CreatureSounds sounds;
        /// The music while walking the island, and the creature creator's (the same as the cell creator's). One fades out as the other comes in.
        public Spork.Menu.CreatorMusic music, creatorMusic;
        int stepsHeard, jumpsHeard;
        float nextStepSound, nextHappySound;
        bool nestHintShown;
        public LandPlayer player;
        public LandCamera cam;
        public LandFood food;
        public Wildlife wild;
        public LandHud hud;
        public CreatureEditor editor;
        public SpeciesMaker maker;
        public TribeMaker tribeMaker;
        public CivMaker civMaker;
        /// Pictures of the parts for the editor's list (made by the builder; named by part id).
        public Texture2D[] partIcons;
        /// The parts found so far: the starter extras, the parts the fish brought, and whatever has been found since.
        public readonly HashSet<string> unlocked = new HashSet<string>();
        bool hasWalked;
        public PausePanel pause;
        public SpeciesBook book;
        public DayCycle day;
        public LandLook look;
        /// One thing to do at a time, and what happens by itself now and then (meteor showers, fires).
        public LandGoals goals;
        public LandEvents events;
        public readonly Gameplay.AutoSave autoSave = new Gameplay.AutoSave();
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
        /// Typing this while walking opens the designer's tribe maker (the strangers who land in the tribe stage).
        public const string TribeCode = "sporktrb";
        /// Typed while walking, this opens the maker for the modern war stage's civilizations.
        public const string CivCode = "sporkciv";
        /// Typing these while walking starts a meteor shower, or a fire (for testing).
        public const string StarsCode = "skyfall", BurnCode = "wildfire";
        /// Typing this while walking fills the brain bar and goes straight to the hilltop scene and the tribe stage (for testing).
        public const string FireCode = "gotribe";

        void Start()
        {
            // A new island every time you come here; carrying on a saved game brings back the one it was saved on.
            var saved = Gameplay.SaveGame.TakePending(Gameplay.StageHandoff.CreatureScene);
            BuildWorld(saved != null ? saved.map : Island.UseNew());
            if (saved != null) LoadSave(saved);
            else BeginFromHandoff();
            events.on = true;
        }

        /// Straight after the fish stage's ending the fish is waiting in the hand-off; played on its own, the stage starts
        /// with a starter creature.
        public void BeginFromHandoff()
        {
            var (fish, fishDna) = Gameplay.StageHandoff.TakeFish();
            Begin(fish, fishDna);
        }

        /// Builds the stage on island number map (see Island.Map).
        public void BuildWorld(int map = 0)
        {
            Island.Use(map);
            Instance = this;
            CellAssets.part = partMaterial;
            CellAssets.glow = glowMaterial;
            CreatureSkins.template = skinMaterial;
            Atmosphere(Camera.main);
            island = new GameObject("Island").AddComponent<Island>();
            island.Build(partMaterial, waterMaterial, groundMaterial);
            food = new GameObject("Food").AddComponent<LandFood>();
            food.Init(island);
            wild = new GameObject("Wildlife").AddComponent<Wildlife>();
            wild.Init(this);
            bones = new GameObject("Bone piles").AddComponent<BonePiles>();
            bones.Init(island, wild);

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
            Gameplay.Finish.On(camera, Gameplay.Finish.Kind.Land);
            sounds = new GameObject("Creature sounds").AddComponent<CreatureSounds>();
            sounds.Build();
            music = new GameObject("Land music").AddComponent<Spork.Menu.CreatorMusic>();
            music.Build(Spork.Menu.MenuSounds.LandTuneName, Spork.Menu.MenuSounds.LandMusicBase);
            music.isOpen = () => mode != Mode.Editing;
            creatorMusic = new GameObject("Creator music").AddComponent<Spork.Menu.CreatorMusic>();
            creatorMusic.Build();
            creatorMusic.isOpen = () => mode == Mode.Editing && editor != null && editor.IsOpen;
            hud = new GameObject("HUD").AddComponent<LandHud>();
            hud.Build();
            mating = new GameObject("Home nest").AddComponent<LandMating>();
            mating.Init(this);
            nestHintShown = false;
            editor = new GameObject("Creature editor").AddComponent<CreatureEditor>();
            editor.Init(this);
            maker = new GameObject("Species maker").AddComponent<SpeciesMaker>();
            maker.Init(this);
            tribeMaker = new GameObject("Tribe maker").AddComponent<TribeMaker>();
            tribeMaker.Init(this);
            civMaker = new GameObject("Civilization maker").AddComponent<CivMaker>();
            civMaker.Init(this);
            pause = new GameObject("Pause").AddComponent<PausePanel>();
            pause.Build();
            pause.onSave = Save;
            book = new GameObject("Creature book").AddComponent<SpeciesBook>();
            book.Build(this);
            day = new GameObject("Time of day").AddComponent<DayCycle>();
            day.Init(camera, glowMaterial);
            look = LandLook.Make(camera, island);
            events = new GameObject("Events").AddComponent<LandEvents>();
            events.Init(this, Application.isPlaying ? System.Environment.TickCount : 5);
            goals = new LandGoals(this);
            ending = new GameObject("Hilltop ending").AddComponent<HilltopEnding>();
            ending.Init(this);
            if (Keyboard.current != null) Keyboard.current.onTextInput += OnTyped;
            xp = 0;
            found.Clear();
            unlocked.Clear();
            hasWalked = false;
            FillBelly();
            goals.Begin();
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
            RenderSettings.skybox = Spork.Cell.Sea.Look("LandSky");
            LandLook.Air(Island.Haze, Island.Sky, new Color(0.3f, 0.55f, 0.88f), FindAnyObjectByType<Light>(), 0f);
            // (The rippling light is only for under the sea.)
            Spork.Cell.Sea.Sunlight(0f, -100f, 1f);
            // (Nor is there a tribe's fire yet.)
            Shader.SetGlobalColor("_SporkFireColor", Color.clear);
            Shader.SetGlobalInteger("_SporkLampCount", 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.7f, 0.78f, 0.9f);
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.55f, 0.6f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.26f, 0.3f);
            if (c != null)
            {
                c.clearFlags = CameraClearFlags.Skybox;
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
            goals.Begin();
            OpenEditor(true);
        }

        // ---------- Saving ----------

        /// A creature's name in the save: its nest and its place there ("4.2").
        string Id(WildCreature w) => w.nest != null ? wild.nests.IndexOf(w.nest) + "." + w.nest.members.IndexOf(w) : null;

        WildCreature FromId(string id)
        {
            var bits = id != null ? id.Split('.') : null;
            if (bits == null || bits.Length != 2 || !int.TryParse(bits[0], out int n) || !int.TryParse(bits[1], out int m)) return null;
            if (n < 0 || n >= wild.nests.Count || m < 0 || m >= wild.nests[n].members.Count) return null;
            return wild.nests[n].members[m];
        }

        /// Save (pause menu): the creature, DNA, XP, found parts and places, friends and beaten species, dug bone piles,
        /// the pack, and where the creature stands.
        public bool Save()
        {
            var s = new Gameplay.SaveData
            {
                stage = Gameplay.StageHandoff.CreatureScene, map = Island.Map, creature = design.Clone(), dna = dna, xp = xp, deaths = deaths,
                position = player.transform.position, yaw = player.transform.eulerAngles.y, health = player.health, hunger = player.hunger,
                landGoal = (int)goals.At, landCount = goals.count
            };
            s.unlocked.AddRange(unlocked);
            s.places.AddRange(found);
            for (int i = 0; i < wild.nests.Count; i++)
            {
                var n = wild.nests[i];
                if (n.fought) s.foughtNests.Add(i);
                if (n.beaten) s.beatenNests.Add(i);
                if (n.met) s.metNests.Add(i);
                foreach (var w in n.members)
                {
                    if (w.friend) s.friends.Add(Id(w));
                    if (w.beatenOnce) s.beatenOnce.Add(Id(w));
                }
            }
            foreach (var w in wild.pack) { var id = Id(w); if (id != null) s.pack.Add(id); }
            for (int i = 0; i < bones.piles.Count; i++) if (bones.piles[i].dug) s.dugPiles.Add(i);
            return Gameplay.SaveGame.Write(s);
        }

        /// Continue: carries on from a save, walking where the creature was when it was saved.
        public void LoadSave(Gameplay.SaveData s)
        {
            design = s.creature ?? CreatureDesign.Starter();
            dna = s.dna;
            xp = Mathf.Clamp(s.xp, 0, Brain.Total);
            deaths = s.deaths;
            unlocked.Clear();
            foreach (var id in s.unlocked) unlocked.Add(id);
            foreach (var def in CreaturePartCatalog.Starters) unlocked.Add(def.id);
            foreach (var p in design.parts) unlocked.Add(p.id);
            found.Clear();
            foreach (var p in s.places) found.Add(p);
            foreach (int i in s.foughtNests) if (i >= 0 && i < wild.nests.Count) wild.nests[i].fought = true;
            foreach (int i in s.metNests) if (i >= 0 && i < wild.nests.Count) wild.nests[i].met = true;
            foreach (var id in s.beatenOnce) { var w = FromId(id); if (w != null) w.beatenOnce = true; }
            foreach (var id in s.friends) { var w = FromId(id); if (w != null) w.friend = true; }
            foreach (var n in wild.nests) if (n.members.Count > 0 && n.members.TrueForAll(m => m.friend)) n.befriended = true;
            foreach (int i in s.beatenNests)
            {
                if (i < 0 || i >= wild.nests.Count) continue;
                wild.nests[i].beaten = true;
                // Its nest is left empty.
                foreach (var w in wild.nests[i].members) { w.gone = true; w.gameObject.SetActive(false); }
            }
            foreach (int i in s.dugPiles) if (i >= 0 && i < bones.piles.Count) bones.MarkDug(bones.piles[i]);
            hasWalked = true;
            nestHintShown = true;
            player.Apply(design);
            player.power = Brain.PowerAt(xp);
            player.health = Mathf.Clamp(s.health, 0.2f, 1f);
            FillBelly(s.hunger);
            var at = s.position;
            if (Island.Out(at.x, at.z) > 1f || Island.Depth(at.x, at.z) > Island.WadeDepth) at = NestFront;
            at.y = Island.Height(at.x, at.z);
            player.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, s.yaw, 0f));
            player.velocity = Vector3.zero;
            cam.yaw = s.yaw;
            cam.follow = true;
            cam.Snap();
            foreach (var id in s.pack) wild.Invite(FromId(id));
            wild.PackToPlayer(player);
            goals.Begin(s.landGoal, s.landCount);
            mode = Mode.Walking;
            hud.Show(true);
            RefreshHud();
            hud.SetPack(wild.pack.Count);
            hud.Toast("Welcome back! " + design.name + " carries on where you saved.", 5f);
            // It was clever enough already: on to the hilltop and the first fire.
            if (Brain.Full(xp)) ending.Begin();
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

        /// Opens the creature editor. newCreature: the first time, straight after the fish stage. lastTime: before the first fire.
        public void OpenEditor(bool newCreature = false, bool lastTime = false)
        {
            events.Stop();
            goals.Hide();
            mode = Mode.Editing;
            // Always good light to work in, whatever the time outside.
            day.Noon();
            cam.follow = false;
            hud.Show(false);
            editor.Open(design, dna, unlocked, newCreature, lastTime);
        }

        // ---------- The secret species, tribe and civilization makers ----------

        public void OpenMaker()
        {
            LeaveIsland();
            maker.Show(true);
        }

        public void OpenTribeMaker()
        {
            LeaveIsland();
            tribeMaker.Show(true);
        }

        public void OpenCivMaker()
        {
            LeaveIsland();
            civMaker.Show(true);
        }

        /// Out of the walking view, into a maker's list.
        void LeaveIsland()
        {
            events.Stop();
            goals.Hide();
            mode = Mode.Editing;
            day.Noon();
            cam.follow = false;
            hud.Show(false);
            // The tribe code ends in a B, which is also the book's key.
            book.Show(false);
        }

        public void CloseMaker()
        {
            maker.Show(false);
            tribeMaker.Show(false);
            civMaker.Show(false);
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

        /// The same for a tribe's creature.
        public void EditTribe(CreatureDesign d, System.Action<CreatureDesign> done)
        {
            tribeMaker.Show(false);
            editor.OpenForTribe(d, saved =>
            {
                done(saved);
                tribeMaker.Show(true);
            });
        }

        /// The same for a civilization's creature. The creator only closes once it has a name of its own.
        public void EditCiv(Spork.ModernWarStage.CivEntry e, System.Action<CreatureDesign> done)
        {
            civMaker.Show(false);
            editor.OpenForTribe(e.design, saved =>
            {
                done(saved);
                civMaker.Show(true);
            }, d => Spork.ModernWarStage.CivLibrary.NameTrouble(d.name, e));
        }

        /// The editor's Walk!: the creature takes its new shape and stands at its nest.
        public void CloseEditor(CreatureDesign d, int dnaLeft)
        {
            dna = dnaLeft;
            if (editor.LastTime)
            {
                design = d;
                ending.LightTheFire();
                return;
            }
            hud.Show(true);
            autoSave.Soon();
            StartWalking(d);
            mating.Hatch();
            if (!hasWalked)
            {
                hasWalked = true;
                hud.Toast(design.name + " has legs now! Walk with W and the mouse, Space to jump. What to do next is at the top. Eating, making friends and fighting grow your brain.", 12f);
            }
            else goals.Changed();
        }

        public void StartWalking(CreatureDesign d)
        {
            design = d;
            player.Apply(design);
            player.power = Brain.PowerAt(xp);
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
            hud.SetHunger(player.hunger, player.hunger <= HungryAt);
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
                player.power = Brain.PowerAt(xp);
                hud.Toast(now >= Brain.Segments ? "Your brain is full! " + design.name + " is getting clever." : "Your brain grew! (" + now + " of " + Brain.Segments + ")");
                OnBrainUp?.Invoke(now);
                if (now >= Brain.Segments)
                {
                    OnBrainFull?.Invoke();
                    // The brain is full: the stage ends on the hilltop.
                    if (mode == Mode.Walking && ending != null) ending.Begin();
                }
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

        // ---------- Meeting the species ----------

        /// How close to a nest counts as having met the species.
        public const float MeetWithin = 20f;

        /// Coming near a nest for the first time: say who lives there and how they act.
        void CheckNests()
        {
            var p = player.transform.position;
            foreach (var n in wild.nests)
            {
                if (n.met) continue;
                bool near = n.fought || n.HasFriend || new Vector2(p.x - n.at.x, p.z - n.at.z).magnitude < MeetWithin;
                if (!near) continue;
                n.met = true;
                if (!n.beaten) hud.Toast("You met the " + n.Name + "! " + Tip(n.entry.kind) + "  (B: creature book)", 5f);
            }
        }

        /// How a kind of creature acts, in a few words.
        public static string Tip(CreatureKind k) => k switch
        {
            CreatureKind.Shy => "Shy: walk up to them, don't run.",
            CreatureKind.Fierce => "Fierce: they guard their nest. Copy a move (1, 2, 3) to calm one down, or fight.",
            CreatureKind.Giant => "Giant: huge and strong, but slow.",
            _ => "Calm: they only fight if you do.",
        };

        // ---------- Eating ----------

        /// The food the creature can eat or shake right here, as a hint ("Left click: shake the tree").
        string Hint()
        {
            if (social.Active) return null;
            var near = wild.InReach(player, 1.5f);
            if (near != null) return near.Giant ? "Left click: fight the giant " + near.Name
                : near.nest != null && near.nest.fought ? "Left click: fight the " + near.Name
                : "Left click: fight the " + near.Name + "    1, 2, 3: make friends";
            var pal = wild.InReach(player, 1.5f, null, false);
            if (pal != null && pal.friend)
                return pal.inPack ? "E: send the " + pal.Name + " home"
                    : wild.PackFull ? "Your friend, the " + pal.Name + " (your pack is full)"
                    : "E: invite the " + pal.Name + " to your pack (" + wild.pack.Count + "/" + Wildlife.MaxPack + ")";
            if (pal != null && !pal.Giant) return "1, 2, 3: make friends with the " + pal.Name;
            if (bones.digging != null) return "Digging through the bones... " + Mathf.RoundToInt(bones.progress * 100f) + "%";
            if (bones.InReach(player.transform.position, player.Radius) != null) return "Hold E: dig through the bones";
            if (mating.AtNest(player.transform.position) && !mating.Active) return "E: call a mate";
            var s = player.stats;
            var mouth = player.body.MouthPoint;
            float reach = MouthReach * player.size;
            var body = wild.BodyInReach(mouth, reach + 1f);
            if (body != null) return s.CanEatMeat ? "Walk into the " + body.Name + " to eat it (" + (body.Bites - body.bitesTaken) + " bites left)" : "Your mouth can't eat meat";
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
                if (food.Pick(picking)) AteFruit();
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
            // (A long raised neck bends down to the ground.)
            var low = new Vector3(mouth.x, Mathf.Min(mouth.y, player.transform.position.y + 1f), mouth.z);
            var f = food.Reachable(low, reach, s.CanEatPlants, s.CanEatMeat);
            if (f != null)
            {
                food.Eat(f);
                if (f.kind == LandFoodKind.Meat) AteMeat(); else AteFruit();
                return;
            }
            // A creature you have beaten: a mouth that eats meat takes bites out of it.
            if (s.CanEatMeat && clock >= nextBite)
            {
                var body = wild.BodyInReach(mouth, reach);
                if (body != null)
                {
                    nextBite = clock + BerryGap;
                    wild.EatBody(body);
                    AteMeat();
                    return;
                }
            }
            if (s.CanEatPlants && clock >= nextBite)
            {
                var bush = food.BushInReach(mouth, reach);
                if (bush != null && food.EatBerry(bush))
                {
                    nextBite = clock + BerryGap;
                    AteFruit();
                }
            }
        }

        public int eaten;

        void AteFruit()
        {
            Ate(FruitDna);
            sounds.EatFruit();
        }

        void AteMeat()
        {
            Ate(MeatDna);
            sounds.EatMeat();
        }

        void Ate(int gotDna)
        {
            eaten++;
            goals.Ate();
            dna += gotDna;
            player.Heal(FoodHeal);
            player.Feed(FoodFill);
            player.body.MouthVisual?.Act(player.clock);
            hud.SetDna(dna);
            AddXp(Brain.EatXp, "food");
        }

        /// DNA for something else (why: shown in the little pop-up).
        public void GetDna(int much, string why)
        {
            dna += much;
            hud.SetDna(dna);
            hud.Pop("+" + much + " DNA  " + why);
        }

        // ---------- Hunger ----------

        /// How long a full belly lasts (seconds of walking about; sprinting burns it faster), and how much each bite fills it.
        public const float BellyTime = 300f, SprintHunger = 1.6f, FoodFill = 0.2f;
        /// At this and below the stomach growls: every GrowlGap seconds, or sooner when the belly is empty.
        public const float HungryAt = 0.3f, GrowlGap = 11f, StarvingGrowlGap = 6f;
        /// With an empty belly it is hurt this much, this often: about a minute from full health to none.
        public const float StarveHurt = 0.05f, StarveGap = 3f;
        /// Waking up at the nest, the belly is at least this full.
        public const float WakeBelly = 0.5f;
        float growlIn, starveIn;
        bool saidHungry, saidStarving;

        void FillBelly(float to = 1f)
        {
            player.hunger = Mathf.Clamp01(to);
            growlIn = 0f;
            starveIn = StarveGap;
            saidHungry = saidStarving = false;
        }

        void StepHunger(float dt)
        {
            player.hunger = Mathf.Max(0f, player.hunger - dt / BellyTime * (player.Sprinting ? SprintHunger : 1f));
            bool hungry = player.hunger <= HungryAt, starving = player.hunger <= 0f;
            hud.SetHunger(player.hunger, hungry);
            if (!hungry) { saidHungry = saidStarving = false; growlIn = 0f; }
            if (!starving) starveIn = StarveGap;
            if (!hungry) return;
            growlIn -= dt;
            if (growlIn <= 0f)
            {
                growlIn = starving ? StarvingGrowlGap : GrowlGap;
                sounds.Growl();
            }
            if (!saidHungry)
            {
                saidHungry = true;
                hud.Toast("Your stomach is growling. Find something to eat!", 5f, true);
            }
            if (!starving) return;
            if (!saidStarving)
            {
                saidStarving = true;
                hud.Toast("You are starving! Eat something soon, or you will faint.", 5f, true);
            }
            starveIn -= dt;
            if (starveIn > 0f) return;
            starveIn = StarveGap;
            HurtPlayer(StarveHurt);
        }

        // ---------- Making friends ----------

        /// The copy-the-move game with one creature (see Friendship).
        public readonly Friendship social = new Friendship();
        float playerMoveUntil;
        /// How long the player's own move shows after pressing 1, 2 or 3.
        public const float PlayerMoveShow = 1f;

        void StepSocial(float dt)
        {
            var pressed = player.movePressed;
            player.movePressed = SocialMove.None;
            if (pressed != SocialMove.None)
            {
                player.body.move = (int)pressed;
                player.body.moveTime = 0f;
                playerMoveUntil = clock + PlayerMoveShow;
            }
            else if (clock > playerMoveUntil) player.body.move = 0;

            if (!social.Active)
            {
                if (pressed != SocialMove.None) TryMakeFriends();
            }
            else
            {
                var w = social.with;
                var result = social.Step(dt, pressed, player.stats, player.transform.position, wild.pack.Count);
                if (result == Friendship.Result.Friend) Befriend(w);
                else if (result == Friendship.Result.LostInterest)
                {
                    w.interestAt = clock + Friendship.Cooldown;
                    EndSocial();
                    hud.Toast("The " + w.Name + " lost interest. It might try again in a little while.", 4f);
                }
            }
            if (social.Active) hud.SetFriend(social.with.Name, social.bar, Friendship.Name(social.asked), (int)social.asked, social.RingLeft);
            else hud.SetFriend(null, 0f, null, 0, 0f);
        }

        /// 1, 2 or 3 next to a creature: start making friends (or say why it won't).
        void TryMakeFriends()
        {
            var w = wild.InReach(player, 3f, null, false);
            if (w == null) return;
            if (w.Giant) { hud.Toast("Giants can't be befriended. They can only be fought.", 4f); return; }
            if (w.friend) { hud.Toast("The " + w.Name + " is already your friend.", 3f); return; }
            if (w.nest != null && w.nest.fought) { hud.Toast("The " + w.Name + " won't make friends with you: you fought them.", 4f); return; }
            if (clock < w.interestAt) { hud.Toast("The " + w.Name + " isn't interested right now. Try again in a little while.", 4f); return; }
            // A guard coming at you (but not one you hurt) calms down when you do a move: that's how fierce ones are befriended.
            bool guarding = w.state == WildCreature.State.Chase && !w.angry;
            if (w.state != WildCreature.State.Wander && !guarding) { hud.Toast("The " + w.Name + " is too wound up to make friends now.", 3f); return; }
            social.Begin(w);
            w.state = WildCreature.State.Social;
            wild.socialWith = w;
            // The pack leaves it alone while you make friends.
            if (wild.packTarget == w) wild.packTarget = null;
        }

        public void EndSocial()
        {
            social.End();
            wild.socialWith = null;
        }

        /// A full friendship bar: a new friend (XP), and when every creature at its nest is a friend, the whole species
        /// (more XP and a part).
        public void Befriend(WildCreature w)
        {
            EndSocial();
            w.friend = true;
            HappySound();
            hud.Pop("Friend!");
            AddXp(Brain.FriendXp, "new friend");
            var n = w.nest;
            if (n == null) return;
            int friends = n.members.FindAll(m => m.friend).Count;
            if (friends == n.members.Count && !n.befriended)
            {
                n.befriended = true;
                AddXp(Brain.SpeciesFriendXp, "species befriended");
                hud.Toast("The whole " + w.Name + " species is your friend now!" + FoundPartText(), 6f);
            }
            else hud.Toast("The " + w.Name + " is your friend! (" + friends + " of " + n.members.Count + " at its nest)", 4f);
        }

        // ---------- Bone piles ----------

        /// Holding E at a bone pile digs through it; done, it gives a part not found yet (or DNA).
        void StepDigging(float dt)
        {
            var near = wild.InReach(player, 2f, null, false);
            bool held = player.useHeld && (near == null || !near.friend);
            var before = bones.digging;
            var pile = bones.Dig(player.transform.position, player.Radius, held, dt);
            if (bones.digging != null && bones.digging != before) sounds.Dig();
            else if (before != null && bones.digging == null && pile == null) sounds.StopDig();
            if (pile == null) return;
            var def = FindPart();
            if (def != null)
            {
                HappySound();
                hud.Toast("You dug through the old bones and found a new part: " + def.name + "!", 5f);
            }
            else
            {
                dna += BonePiles.DnaInstead;
                hud.SetDna(dna);
                hud.Toast("You dug through the old bones: +" + BonePiles.DnaInstead + " DNA.", 4f);
            }
        }

        // ---------- The pack ----------

        /// E: next to a friend, invite it to the pack (or send a pack friend home).
        void Use()
        {
            var pal = wild.InReach(player, 2f, null, false);
            if (pal == null || !pal.friend)
            {
                // Bones are dug by holding E (StepDigging); at the nest E calls a mate.
                if (bones.InReach(player.transform.position, player.Radius) == null && mating.Call()) sounds.MateCall();
                return;
            }
            if (pal.inPack)
            {
                wild.SendHome(pal);
                hud.Toast("The " + pal.Name + " went home to its nest.", 3f);
            }
            else if (wild.PackFull) hud.Toast("Your pack is full (" + Wildlife.MaxPack + "). Send one home first (E next to it).", 4f);
            else if (wild.Invite(pal))
                hud.Toast("The " + pal.Name + " joined your pack! (" + wild.pack.Count + " of " + Wildlife.MaxPack + ") It follows you and helps you fight.", 5f);
        }

        public void PackFriendBeaten(WildCreature m) =>
            hud.Toast("The " + m.Name + " was beaten and went home. You can invite it again later.", 4f);

        // ---------- Fighting ----------

        /// The creature being fought (shown in the target bar), and until when it stays shown.
        public WildCreature fighting;
        float fightingUntil, nextAttack;
        public int deaths;
        /// How often the player can attack, and how long the target bar stays after the last hit.
        public const float AttackGap = 0.45f, TargetShowTime = 6f;
        /// A tenth of the DNA is lost when the creature is beaten.
        public const float DeathDnaLoss = 0.1f;
        /// How fast a hit pushes a creature back.
        public const float KnockBack = 2.5f;

        /// The player's best attack right now: bite, claw or tail club, or a horn charge while sprinting.
        public float AttackPower
        {
            get
            {
                var s = player.stats;
                float a = Mathf.Max(s.bite, Mathf.Max(s.claw, s.club));
                if (player.Sprinting) a = Mathf.Max(a, s.charge * 1.3f);
                return a * Mathf.Lerp(1f, player.power, 0.6f);
            }
        }

        /// Left click on a creature in reach: hit it with the best attack (spikes on it hurt the biter).
        public bool Attack(WildCreature w)
        {
            if (w == null || !w.Awake || clock < nextAttack) return false;
            if (social.with == w) EndSocial();
            nextAttack = clock + AttackGap;
            sounds.Bite();
            player.body.MouthVisual?.Act(player.clock);
            float dmg = wild.Hit(w, AttackPower);
            if (dmg > 0f) look?.Impact(w.Position, w.Height * 0.5f);
            hud.Damage(w.Position + Vector3.up * (w.Height + 0.4f), dmg, cam.Cam);
            // The hit knocks it back a little (giants don't budge).
            var away = w.Position - player.transform.position; away.y = 0f;
            if (w.Awake && !w.Giant && away.sqrMagnitude > 1e-4f) w.velocity += away.normalized * KnockBack;
            if (w.stats.spikes > 0f && player.stats.bite >= Mathf.Max(player.stats.claw, player.stats.club)) HurtPlayer(0.03f * w.stats.spikes);
            wild.packTarget = w;
            fighting = w;
            fightingUntil = clock + TargetShowTime;
            return true;
        }

        /// A wild creature bites the player (the player's back spikes hurt it back).
        public void WildHitsPlayer(WildCreature w)
        {
            HurtPlayer(w.Damage);
            look?.Impact(player.transform.position, player.Radius);
            if (wild.packTarget == null || !wild.packTarget.Awake) wild.packTarget = w;
            if (player.stats.spikes > 0f && w.Awake) wild.Hit(w, 0.4f * player.stats.spikes);
            fighting = w;
            fightingUntil = clock + TargetShowTime;
        }

        public void HurtPlayer(float amount)
        {
            // (The ending or the egg may have started earlier in this same moment: nothing can hurt it then.)
            if (player.health <= 0f || mode != Mode.Walking) return;
            player.Hurt(amount);
            hud.Hurt();
            hud.SetHealth(player.health);
            if (player.health <= 0f) Die();
        }

        /// Beaten: wake at the nest with full health, a tenth of the DNA lost.
        public void Die()
        {
            deaths++;
            events.Stop();
            int lost = Mathf.CeilToInt(dna * DeathDnaLoss);
            dna -= lost;
            mating.Cancel();
            if (social.Active) EndSocial();
            wild.CalmDown();
            player.Heal(1f);
            FillBelly(Mathf.Max(player.hunger, WakeBelly));
            player.velocity = Vector3.zero; player.vy = 0f; player.grounded = true; player.walkTo = null;
            player.transform.SetPositionAndRotation(NestFront, Quaternion.LookRotation(Vector3.forward));
            wild.PackToPlayer(player);
            cam.yaw = 0f;
            cam.Snap();
            fighting = null;
            RefreshHud();
            hud.Toast(design.name + " was beaten and woke up at the nest." + (lost > 0 ? " Lost " + lost + " DNA." : ""), 5f, true);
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

        /// A friend made or a part found. Both at the same moment (the last friend of a species) hum only once.
        void HappySound()
        {
            if (clock < nextHappySound) return;
            nextHappySound = clock + 0.5f;
            sounds.Friend();
        }

        /// A soft footstep each time a foot lands, and a "hup!" for each jump.
        void StepSounds()
        {
            if (player.jumps != jumpsHeard) { jumpsHeard = player.jumps; sounds.Jump(); }
            if (player.body.steps == stepsHeard) return;
            stepsHeard = player.body.steps;
            if (clock < nextStepSound || !player.grounded) return;
            nextStepSound = clock + CreatureSounds.StepGap;
            sounds.Step();
        }

        /// Finds a random part not found yet (unlocks it), and says so. Empty if every part is found already.
        string FoundPartText()
        {
            var def = FindPart();
            if (def != null) HappySound();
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
            if (Paused || (book != null && book.IsOpen)) return;
            clock += dt;
            food.Step(dt, cam.Cam);
            hud.Step(dt);
            mating.Step(dt);
            hud.StepDamage(dt, cam.Cam);
            if (mode == Mode.Ending) { events.Stop(); goals.Hide(); day.Show(ending.DayTime); ending.Step(dt); look.Keep(new Vector3(Island.NestSpot.x, 0f, Island.NestSpot.y), 3.6f); look.Step(dt, player.transform.position, 1f); return; }
            if (mode == Mode.Walking)
            {
                day.Step(dt, player.transform.position);
                StepPicking(dt);
                player.Step(dt);
                StepSounds();
                wild.Step(dt, player, cam.Cam);
                StepSocial(dt);
                if (player.usePressed) { player.usePressed = false; Use(); }
                StepDigging(dt);
                if (!nestHintShown && mating.AtNest(player.transform.position) && hasWalked)
                {
                    nestHintShown = true;
                    hud.Toast("This is your nest. Press E here to call a mate: you lay an egg and can change your creature in the editor.", 7f);
                }
                hud.SetPack(wild.pack.Count);
                events.Step(dt);
                StepLook(dt);
                cam.Step(dt);
                StepFighting();
                StepEating();
                hud.SetHint(Hint());
                if (clock >= nextPlaceCheck) { nextPlaceCheck = clock + 0.5f; CheckPlaces(); CheckNests(); }
                StepHunger(dt);
                goals.Step(dt);
                hud.SetHealth(player.health);
                hud.SetStamina(player.stamina, player.tired);
                hud.StepStamina(player.Sprinting, dt);
            }
        }

        /// Trodden grass, dust under feet and the view's little movements.
        void StepLook(float dt)
        {
            var at = player.transform.position;
            bool down = player.grounded;
            float size = Mathf.Max(0.7f, player.Radius);
            if (down) { look.Tread(at, size * 1.5f); look.Walk(player, at, size, player.Sprinting); }
            foreach (var w in wild.all)
            {
                var p = w.transform.position;
                if (!w.gameObject.activeInHierarchy || (p - at).sqrMagnitude > 40f * 40f) continue;
                float r = Mathf.Max(0.5f, w.Radius);
                look.Tread(p, r * 1.4f);
                look.Walk(w, p, r, false);
            }
            look.Keep(new Vector3(Island.NestSpot.x, 0f, Island.NestSpot.y), 3.6f);
            foreach (var n in wild.nests) if ((n.at - at).sqrMagnitude < 45f * 45f) look.Keep(n.at, 2.6f);
            if (player.landed > 2f)
            {
                look.Land(at, size, player.landed);
                cam.Dip(player.landed);
            }
            player.landed = 0f;
            cam.rush = player.Sprinting ? 1f : 0f;
            look.Step(dt, at, 1f);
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
            else if (typed.EndsWith(TribeCode))
            {
                typed = "";
                OpenTribeMaker();
            }
            else if (typed.EndsWith(CivCode))
            {
                typed = "";
                OpenCivMaker();
            }
            else if (typed.EndsWith(StarsCode) || typed.EndsWith(BurnCode))
            {
                events.Begin(typed.EndsWith(StarsCode) ? LandEvents.Kind.Stars : LandEvents.Kind.Fire);
                typed = "";
            }
            else if (typed.EndsWith(FireCode))
            {
                typed = "";
                AddXp(Brain.Total);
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
                if (book.IsOpen) book.Show(false);
                else if (pause.IsOpen) pause.Escape();
                else if (mode == Mode.Walking) pause.Open();
            }
            if (kb != null && kb.bKey.wasPressedThisFrame && !Paused && (book.IsOpen || mode == Mode.Walking)) book.Show(!book.IsOpen);
            // The mouse turns the creature while walking, so the pointer is hidden and held; it shows in pointer mode (Tab) and menus.
            bool locked = mode == Mode.Walking && !Paused && !player.pointerMode && Application.isFocused;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
            if (mode == Mode.Walking && !Paused && !book.IsOpen) player.ReadInput();
            Step(Time.deltaTime);
            StepAutoSave(Time.deltaTime);
        }

        /// Saves the game by itself now and then, while walking.
        public void StepAutoSave(float dt)
        {
            if (mode == Mode.Walking && !Paused && !book.IsOpen && autoSave.Step(dt, Save)) hud.Pop("Game saved");
        }

        void OnApplicationQuit()
        {
            if (Gameplay.AutoSave.On && mode == Mode.Walking) Save();
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.Menu;
using Spork.TribeStage;
using Spork.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spork.WarStage
{
    /// Sets up and runs the war stage: the same island and village, on the evening after the tribe stage. It opens with the
    /// discovery (see Discovery); then you build a gun (see GunMaker) and walk about outside in first person with it. The rest is added
    /// piece by piece (specs/war-stage.md).
    public class WarStageGame : MonoBehaviour
    {
        [Header("Shared with the other stages")]
        public Material partMaterial;
        public Material glowMaterial;
        public Material skinMaterial;
        public Material waterMaterial;
        public Material groundMaterial;

        public const string SceneName = StageHandoff.WarScene;
        /// Typing this on the card or outside shows the discovery again, without saving anything (for testing).
        public const string AgainCode = TribeStageGame.WarCode;
        /// Typing this outside at home shows how it all ends, without saving anything (for testing).
        public const string EndCode = "reunion";
        /// And this lets boats attack the village at once, only to look at it.
        public const string BoatsCode = "sails";
        /// The time of day of the discovery.
        public const float Evening = 0.605f;

        /// The whole game: what is saved, with the village in it as it was left.
        public SaveData data;
        /// Only to look at: nothing is saved.
        public bool trial;
        public Camera cam;
        public Island island;
        public DayCycle day;
        public LandLook look;
        /// Flashes, sparks and chips of the shots.
        public Sparks sparks;
        public Discovery discovery;
        /// The story of the four islands, while it is told.
        public SailingStory story;
        public Gulls gulls;
        public Village home;
        public WayFinder finder;
        /// Walking about outside (null until you do).
        public FirstPerson player;
        public Shooting shooting;
        public Punch punch;
        /// The view over a camp that turns yours, while you see it.
        public CampView view;
        public GunHands hands;
        public WarHud hud;
        public GunMaker maker;
        public Camps camps;
        /// Beaten: how long ago (0: you aren't). It gets dark, and you wake up at home.
        public float fallen;
        public const float DarkFor = 1.6f;
        /// They carry you home now.
        public bool Carried => fallen > DarkFor;
        /// Those who have the camps on this island.
        public Color RaiderColour => TribeColours.All[Mathf.Clamp(data.war.RaidersOf(data.war.at).colour, 0, TribeColours.All.Length - 1)];
        public Color TownColour => TribeColours.All[Mathf.Clamp(data.war.town.colour, 0, TribeColours.All.Length - 1)];
        /// You are on one of the other islands.
        public bool Overseas { get; private set; }
        /// Another island is being loaded: here nothing goes on any more.
        bool gone;
        public Boat boat;
        public WarMap map;
        /// On the way over the sea.
        public bool Sailing => boat != null && boat.trip != Boat.Trip.None;
        static readonly List<Discovery.Folk> nobody = new List<Discovery.Folk>();
        /// Those of your village who stand about (nobody on another island).
        public List<Discovery.Folk> Folk => discovery != null ? discovery.folk : nobody;
        public bool Making => maker != null && maker.IsOpen;
        /// The workbench outside, where you can change your gun.
        public Transform bench;
        public PausePanel pause;
        public CreatureSounds sounds;
        /// Everything but your steps and jumps.
        public WarSounds noises;
        public WarMusic music;
        public List<RangeTarget> Targets = new List<RangeTarget>();
        public bool Walking => player != null;
        public bool Paused => pause != null && pause.IsOpen;
        /// When you go outside it is the next morning.
        public const float Morning = 0.05f;
        /// Where you start.
        public Vector3 startAt;
        public float startFacing;
        public Color Colour => TribeColours.All[Mathf.Clamp(data.war.colour, 0, TribeColours.All.Length - 1)];
        public Vector3 fireAt;
        /// Where the hut of the discovery stands: in the place of the village's first hut.
        public Vector3 hutAt;
        public Quaternion hutTurn;
        /// There was a village in the tribe stage, and it stands here as it was left.
        public bool HasVillage => data.tribe != null && data.tribe.members.Count > 0;
        /// How many live in the village besides the chief.
        public int Others => HasVillage ? data.tribe.members.Count(m => !m.chief) : 6;

        void Start()
        {
            var saved = SaveGame.TakePending(SceneName);
            var (from, look_) = StageHandoff.TakeWar();
            if (saved != null) Begin(saved);
            else Begin(from ?? OnItsOwn(Island.UseNew()), from != null && look_);
        }

        /// The stage played without the ones before it.
        public static SaveData OnItsOwn(int map)
        {
            var c = CreatureDesign.Starter();
            return new SaveData { stage = SceneName, map = map, creature = c, war = WarSave.Of(c, TribeColours.For(c)) };
        }

        public void Begin(SaveData d, bool onlyLook = false)
        {
            data = d;
            trial = onlyLook;
            if (data.creature == null || data.creature.sections.Count == 0) data.creature = CreatureDesign.Starter();
            if (data.war == null || data.war.version == 0 || data.war.chief.sections.Count == 0) data.war = WarSave.Of(data.creature, TribeColours.For(data.creature));
            PickRaiders();
            PickTown();
            Isles.Pick(data);
            Kin.Make(data.war);
            Overseas = data.war.at > 0;
            BuildWorld();
            noises = new GameObject("War sounds").AddComponent<WarSounds>();
            noises.Init(this);
            music = new GameObject("War music").AddComponent<WarMusic>();
            music.Init(this);
            if (Overseas)
            {
                GoOut();
                Save();
                if (Keyboard.current != null) Keyboard.current.onTextInput += TypeForCheck;
                return;
            }
            discovery = new GameObject("Discovery").AddComponent<Discovery>();
            discovery.Init(this);
            discovery.Begin(data.war.discovered);
            // (Seen before: straight outside, or to the maker if there is no gun yet.)
            if (data.war.discovered) { if (!data.war.Gun.Finished) OpenMaker(); else if (data.war.story) TellStory(); else GoOut(); }
            // (Closing the game during the scene comes back to its start.)
            Save();
            if (Keyboard.current != null) Keyboard.current.onTextInput += TypeForCheck;
        }

        /// The hardest island belongs to the tribe you got on with worst; without any, to one of the library.
        void PickRaiders()
        {
            var war = data.war;
            if (war.raiderColour >= 0 && !string.IsNullOrEmpty(war.raiders.name)) return;
            // (Not the ones who belong on the island with the mountain of fire.)
            var worst = data.tribe?.strangers?.Where(s => s.entry != null && s.entry.design.sections.Count > 0 && s.entry.name != TribeColours.Fiery).OrderBy(s => s.friends).ThenBy(s => s.hearts).FirstOrDefault();
            war.raiders = (worst != null ? worst.entry : TribeLibrary.Pick(2, new System.Random(data.map)).First(t => t.name != TribeColours.Fiery)).Clone();
            if (string.IsNullOrEmpty(war.raiders.name)) war.raiders.name = "Raiders";
            war.raiderColour = worst != null && worst.colour >= 0 && worst.colour != war.colour ? worst.colour : TribeColours.For(war.raiders.design, new[] { war.colour });
        }

        /// The weak town, and the camps on your island, belong to the tribe you got on with best; without any, to another one of the library.
        void PickTown()
        {
            var war = data.war;
            war.town ??= new Town.Save();
            if (war.town.colour >= 0 && !string.IsNullOrEmpty(war.town.tribe.name)) return;
            var best = data.tribe?.strangers?.Where(s => s.entry != null && s.entry.design.sections.Count > 0 && s.entry.name != war.raiders.name && s.entry.name != TribeColours.Fiery).OrderByDescending(s => s.friends).ThenByDescending(s => s.hearts).FirstOrDefault();
            war.town.tribe = best != null ? best.entry.Clone() : TribeLibrary.Pick(3, new System.Random(data.map + 77)).First(t => t.name != war.raiders.name && t.name != TribeColours.Fiery);
            if (string.IsNullOrEmpty(war.town.tribe.name)) war.town.tribe.name = "Quiet Ones";
            war.town.colour = best != null && best.colour >= 0 && best.colour != war.colour && best.colour != war.raiderColour ? best.colour : TribeColours.For(war.town.tribe.design, new[] { war.colour, war.raiderColour });
        }

        void BuildWorld()
        {
            // (The sea map draws every island first.)
            for (int i = 0; i < Isles.Many; i++) { WarMap.Draw(data.war.MapOf(i, data.map)); FarLands.Of(data.war.MapOf(i, data.map)); }
            Island.Use(data.war.MapOf(data.war.at, data.map));
            TribeDiet.Set(data.creature);
            UiKit.tribe = this;
            CellAssets.part = partMaterial;
            CellAssets.glow = glowMaterial;
            CreatureSkins.template = skinMaterial;
            cam = Camera.main;
            // (As far as the islands on the horizon.)
            cam.farClipPlane = 1000f;
            CreatureStageGame.Atmosphere(cam);
            island = new GameObject("Island").AddComponent<Island>();
            // (The sea is clear and blue near by, and hazy only far out.)
            waterMaterial = new Material(waterMaterial) { hideFlags = HideFlags.DontSave };
            waterMaterial.SetFloat("_TrueFog", 1f);
            island.Build(partMaterial, waterMaterial, groundMaterial);
            fireAt = Ground(new Vector3(Island.NestSpot.x, 0f, Island.NestSpot.y));
            day = new GameObject("Day").AddComponent<DayCycle>();
            day.Init(cam, glowMaterial);
            day.time = Evening;
            Gameplay.Finish.On(cam, Gameplay.Finish.Kind.Land);
            look = LandLook.Make(cam, island);
            look.PlantFlowers();
            sparks = Sparks.Make(cam);
            FarLands.Around(transform, this);
            if (Overseas) { finder = new WayFinder(island, fireAt); return; }
            home = new GameObject("Your village").AddComponent<Village>();
            home.Init("Your village", fireAt, island, finder = new WayFinder(island, fireAt), true);
            home.colour = data.war.colour;
            PlaceBuildings();
            WearEarth();
        }

        public Vector3 Ground(Vector3 p) => new Vector3(p.x, Island.Height(p.x, p.z), p.z);
        /// Dry ground with nothing on it.
        public bool Free(Vector3 p, float room) => Island.Depth(p.x, p.z) < -0.05f && !island.InObstacle(p + Vector3.up * 0.1f, room, out _);

        readonly List<Vector3> built = new List<Vector3>();
        /// Before the door of the nearest hut (or other building) of your village.
        public Vector3 DoorNear(Vector3 p)
        {
            var b = built.OrderBy(h => (h - p).sqrMagnitude).First();
            return b + Vector3.ProjectOnPlane(fireAt - b, Vector3.up).normalized * 2.2f;
        }

        /// The village as it was left. The first hut is the one of the discovery (see hutAt).
        void PlaceBuildings()
        {
            bool found = false;
            foreach (var b in HasVillage ? data.tribe.buildings : new List<TribeSave.SavedBuilding>())
            {
                if (b.progress < 1f) continue;
                var kind = (BuildingKind)b.kind;
                var to = Vector3.ProjectOnPlane(fireAt - b.at, Vector3.up);
                var turn = b.yaw >= 0f ? Quaternion.Euler(0f, b.yaw, 0f) : kind == BuildingKind.Thinking ? Quaternion.Euler(0f, 180f, 0f) : to.sqrMagnitude < 0.01f ? Quaternion.identity : Quaternion.LookRotation(to);
                if (kind == BuildingKind.Hut && !found)
                {
                    found = true;
                    (hutAt, hutTurn) = (b.at, turn);
                    built.Add(b.at);
                    Solid(b.at, Buildings.Of(kind).radius);
                    continue;
                }
                if (kind == BuildingKind.Wall)
                {
                    var wall = new VillageWall { at = b.at, radius = new Vector2(b.far.x - b.at.x, b.far.z - b.at.z).magnitude, gates = b.gates };
                    Buildings.WallModel(wall, home.transform, Colour).position = b.at;
                    finder.walls.AddRange(wall.Strips());
                    finder.Changed(b.at, 1f);
                    continue;
                }
                var model = Buildings.Model(kind, home.transform, Colour);
                if (kind == BuildingKind.Bridge)
                {
                    model.SetPositionAndRotation(b.at, Quaternion.LookRotation(b.far - b.at));
                    model.localScale = new Vector3(1f, 1f, (b.far - b.at).magnitude / Buildings.BridgeModel);
                    finder.bridges.Add(new WayFinder.Strip { a = b.at, b = b.far, width = Buildings.BridgeWidth });
                    continue;
                }
                model.SetPositionAndRotation(b.at, turn);
                if (kind == BuildingKind.Hut) StrangerHuts.Jars(model);
                built.Add(b.at);
                Solid(b.at, kind == BuildingKind.Feast ? FeastGround.Solid : Buildings.Of(kind).radius);
            }
            if (found) return;
            // (A village without a hut gets this one.)
            hutAt = Room();
            hutTurn = Quaternion.LookRotation(Vector3.ProjectOnPlane(fireAt - hutAt, Vector3.up));
            built.Add(hutAt);
            Solid(hutAt, Buildings.Of(BuildingKind.Hut).radius);
        }

        void Solid(Vector3 at, float radius) => island.obstacles.Add(new Island.Obstacle { at = new Vector2(at.x, at.z), radius = radius, top = at.y + 4f, foot = at.y });

        /// The most level free place for a hut near the fire.
        Vector3 Room()
        {
            var best = Ground(fireAt + Vector3.forward * 9f);
            float least = float.MaxValue;
            for (float r = Buildings.Nearest + 1f; r < 20f; r += 1f)
                for (int i = 0; i < 24; i++)
                {
                    float a = i * 15f * Mathf.Deg2Rad;
                    var p = Ground(fireAt + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r);
                    float bad = r * 0.12f + (1f - Island.Normal(p.x, p.z).y) * 40f;
                    if (built.Exists(b => (b - p).magnitude < 6.5f)) bad += 60f;
                    for (int k = 0; k < 8; k++)
                    {
                        var q = Ground(p + new Vector3(Mathf.Cos(k * 0.785f), 0f, Mathf.Sin(k * 0.785f)) * 3.1f);
                        bad += Mathf.Abs(q.y - p.y) * 3f + (Free(q, 1f) ? 0f : 10f);
                    }
                    if (bad < least) (least, best) = (bad, p);
                }
            return best;
        }

        void WearEarth()
        {
            look.WearNone();
            if (Overseas) look.WearPath(boat.beach, startAt, 1.2f, 0.8f);
            else look.Wear(fireAt, 7.4f);
            foreach (var b in built)
            {
                look.Wear(b, 4f);
                look.WearPath(fireAt, b, 1.25f, 0.9f);
            }
            camps?.Wear(look);
            look.WearDone();
        }

        /// The light of the evening; inside there is less of it from all round.
        public void Light(float around)
        {
            day.time = Evening;
            day.Apply();
            if (around >= 1f) return;
            RenderSettings.ambientSkyColor *= around;
            RenderSettings.ambientEquatorColor *= around;
            RenderSettings.ambientGroundColor *= around;
        }

        public void Step(float dt)
        {
            if (gone) return;
            if (!Paused)
            {
                noises.Step(dt);
                music.Step(dt);
            }
            if (Making) { maker.Step(dt); return; }
            if (map != null && map.IsOpen) return;
            if (!Overseas)
            {
                home.Flicker(dt);
                look.Fire(fireAt, 1f, Walking ? day.Night : 0f, dt);
            }
            if (story != null) story.Step(dt);
            else if (Walking) Walk(dt);
            else discovery.Step(dt);
            if (!Paused) sparks.Step(dt);
            Smoke(dt);
            Tidy(dt);
        }

        /// Smoke from the volcano and the holes round it.
        void Smoke(float dt)
        {
            var puffs = look.puffs;
            var eye = cam.transform.position;
            // What the wind carries: sparks from the volcano, or petals.
            bool sparks = Island.Land.kind == LandKind.Guns;
            if ((sparks || Island.Land.kind == LandKind.Best) && puffs.R(0f, 1f) < dt * 4f)
            {
                var from = eye + new Vector3(puffs.R(-13f, 13f), puffs.R(0f, 5f), puffs.R(-13f, 13f)) - LandLook.Wind * 4f;
                if (sparks) puffs.Add(from, LandLook.Wind * puffs.R(1f, 2.4f) + Vector3.up * puffs.R(-0.2f, 0.7f), puffs.R(2.5f, 4.5f), 0.045f, 0.02f, new Color(1f, 0.5f, 0.14f, 0.9f), 0f, 1f);
                else puffs.Add(from, LandLook.Wind * puffs.R(1f, 2.2f) + Vector3.down * puffs.R(0.2f, 0.6f), puffs.R(3f, 5f), 0.075f, 0.065f, new Color(1f, 0.82f, 0.86f, 0.85f));
            }
            for (int i = 0; i < island.vents.Count; i++)
            {
                var at = island.vents[i];
                bool big = i == 0;
                float far = (eye - at).magnitude;
                if (!big && far > 90f || puffs.R(0f, 1f) > dt * (big ? 3.2f : 1.6f)) continue;
                float s = big ? 1f : 0.13f;
                var grey = Color.Lerp(new Color(0.36f, 0.3f, 0.32f), RenderSettings.fogColor, big ? Mathf.InverseLerp(90f, 420f, far) * 0.75f : 0.2f);
                grey.a = big ? 0.5f : 0.24f;
                if (big)
                {
                    // (A column that leans with the wind: puffs swell anywhere along it, and rise.)
                    float up = Mathf.Pow(puffs.R(0f, 1f), 1.3f);
                    grey.a = 0.62f * (1f - 0.75f * up);
                    puffs.Add(at + Vector3.up * (4f + up * 78f) + LandLook.Wind * (up * up * 55f) + new Vector3(puffs.R(-4f, 4f), 0f, puffs.R(-4f, 4f)) * (1f + up), Vector3.up * 5f, puffs.R(8f, 12f), 5f + 9f * up, 9f + 19f * up, Color.Lerp(grey, RenderSettings.fogColor, up * 0.35f) * new Color(1f, 1f, 1f, 0f) + new Color(0f, 0f, 0f, grey.a), -5f);
                }
                else puffs.Add(at + new Vector3(puffs.R(-5f, 5f), 1f, puffs.R(-5f, 5f)) * s, Vector3.up * puffs.R(5f, 7.5f) * 0.25f + LandLook.Wind * puffs.R(1.6f, 3f) * 0.3f, puffs.R(2.5f, 4f), 5f * s, puffs.R(13f, 19f) * s, grey, -0.8f);
                // Its glow on the smoke.
                if (big) puffs.Add(at + Vector3.up * 3f, Vector3.up * 2.5f, 2.4f, 13f, 19f, new Color(1f, 0.42f, 0.12f, 0.16f), 0f, 1f);
                if (puffs.R(0f, 1f) < 0.7f) puffs.Add(at + new Vector3(puffs.R(-6f, 6f), 0.5f, puffs.R(-6f, 6f)) * s, new Vector3(puffs.R(-1f, 1f), puffs.R(4f, 9f) * Mathf.Max(s, 0.3f), puffs.R(-1f, 1f)), puffs.R(1.2f, 2.4f), 0.22f * Mathf.Max(s, 0.3f), 0.04f, new Color(1f, 0.55f, 0.15f, 1f), 1.5f, 1f);
            }
        }

        // ---------- Outside ----------

        /// To the gun maker: after the discovery, or from the workbench outside.
        public void OpenMaker()
        {
            if (Making) return;
            float was = day.time;
            bool outside = Walking;
            if (outside) { hud.canvas.enabled = false; hands.gameObject.SetActive(false); player.LetGo(); }
            else discovery.Leave();
            Firelight.Dark();
            // (There it is always the middle of the day, also in the pictures of the parts.)
            day.time = 0.22f;
            day.Apply();
            if (maker == null) { maker = new GameObject("Gun maker").AddComponent<GunMaker>(); maker.Init(this); }
            maker.Open(() =>
            {
                if (!outside) { data.war.story = true; Save(); TellStory(); return; }
                day.time = was;
                day.Apply();
                hud.canvas.enabled = true;
                hands.gameObject.SetActive(true);
                hands.SetGun(data.war.Gun);
                shooting.SetGun(data.war.Gun);
                player.gunAway = false;
                camps.squad.Refresh();
                player.Step(0f);
                hands.Step(0f);
                hud.events.Add($"You carry your {GunDesign.NameOf(data.war.Gun.type).ToLowerInvariant()} now.");
            });
        }

        /// Why there is a war; then outside.
        void TellStory()
        {
            discovery.Leave();
            Firelight.Dark();
            Trimmings.Grade(look.gameObject);
            story = new GameObject("Sailing story").AddComponent<SailingStory>();
            story.Init(this, () =>
            {
                story = null;
                data.war.story = false;
                data.war.lesson = 1;
                GoOut();
                Save();
            });
        }

        /// Out of the hut: the next morning, on your own feet, with your gun.
        public void GoOut()
        {
            if (Walking) return;
            if (!Overseas) discovery.Leave();
            Firelight.Dark();
            day.time = Morning;
            day.Apply();
            Trimmings.Grade(look.gameObject);
            sounds = new GameObject("Sounds").AddComponent<CreatureSounds>();
            sounds.Build();
            shooting = new Shooting(this);
            punch = new Punch(this);
            player = new GameObject("Player").AddComponent<FirstPerson>();
            player.Init(this, data.war.chief, ChiefHeight());
            if (Overseas)
            {
                // On the beach, a little way up from the boat.
                var beach = Boat.Landing(this);
                var inland = -Vector3.ProjectOnPlane(beach, Vector3.up).normalized;
                startFacing = Quaternion.LookRotation(inland).eulerAngles.y;
                startAt = finder.Snap(Ground(beach + inland * 7f), 5f, out var up) ? up : beach;
                fireAt = startAt;
                boat = new Boat(this, beach);
                data.war.isles[data.war.at - 1].landed = true;
            }
            else
            {
                // Before the door, a little further on if something stands there.
                startAt = Ground(hutAt + hutTurn * Vector3.forward * 4.2f);
                for (int i = 0; i < 60 && !Clear(startAt); i++)
                    startAt = Ground(hutAt + hutTurn * Quaternion.Euler(0f, (i % 12 + 1) / 2 * (i % 2 == 0 ? 15f : -15f), 0f) * Vector3.forward * (4.2f + i / 12 * 0.8f));
                Targets = RangeTarget.Place(this, startAt, out startFacing);
                boat = new Boat(this, Boat.NearBeach(this, startAt));
            }
            PlaceBench();
            camps = new Camps(this);
            WearEarth();
            hands = new GameObject("Gun").AddComponent<GunHands>();
            hands.Init(this);
            hud = new GameObject("War HUD").AddComponent<WarHud>();
            hud.Build(this);
            map = new GameObject("Sea map").AddComponent<WarMap>();
            map.Build(this);
            pause = new GameObject("Pause").AddComponent<PausePanel>();
            pause.Build();
            pause.onSave = Save;
            pause.AddMore("Show me how to play", () => !Overseas && !hud.lessons.On, () => { pause.Close(); hud.lessons.Begin(); });
            pause.AddMore("Many years later", () => data.war.ended, () => { pause.Close(); ToModern(); });
            player.Stand(startAt, startFacing);
            hands.Step(0f);
            gulls = new Gulls(this);
            gulls.Step(0f);
            if (data.war.sailing) { data.war.sailing = false; boat.Arrive(); }
            foreach (var words in data.war.tell) hud.events.Add(words, 12f);
            bool told = data.war.tell.Count > 0;
            data.war.tell.Clear();
            if (Overseas)
            {
                var isle = data.war.isles[data.war.at - 1];
                hud.events.Add($"The island of the {isle.tribe.name}. {(data.war.at == 1 ? "Gun lovers" : "They")} have {camps.all.Count - camps.Taken} camps here.", 12f);
                return;
            }
            if (data.war.lesson > 0) { hud.lessons.Begin(data.war.lesson - 1); return; }
            if (told || Sailing) return;
            hud.events.Add("Your gun works! Try it on the targets.", 8f);
            Taught();
        }

        /// What there is to know about your island, once you know how everything works.
        public void Taught()
        {
            string them = data.war.town.tribe.name;
            if (camps.town != null && camps.town.save.state == 0) hud.events.Add("Shells lie on the beaches and in the camps. A gift of shells wins the town's trust.", 14f);
            if (camps.Hunting) hud.events.Add($"The {them} have camps here (the flags at the top). Some roam about with spears: keep away from them!", 14f);
        }

        /// How long there has been nothing left to do here; so long after that, it ends.
        float calm;
        public const float EndPause = 7f;

        /// Every town is settled, and you are home: the families that were lost come back.
        void WaitForEnd(float dt)
        {
            if (data.war.ended || Overseas || !data.war.AllSettled || hud.Talking || fallen > 0f || camps.Fighting || Sailing || view != null) { calm = 0f; return; }
            if (calm == 0f) hud.events.Add("The war is over! Look, boats are coming to your island.", 8f);
            calm += dt;
            if (calm >= EndPause) TellEnd();
        }

        bool onlyShown;
        /// shown: only to look at, nothing is saved.
        public void TellEnd(bool shown = false)
        {
            onlyShown = shown;
            calm = 0f;
            player.LetGo();
            hud.canvas.enabled = false;
            hands.gameObject.SetActive(false);
            float was = day.time;
            story = new GameObject("Homecoming").AddComponent<SailingStory>();
            story.ending = true;
            story.Init(this, () =>
            {
                story = null;
                day.time = was;
                day.Apply();
                hud.canvas.enabled = true;
                hands.gameObject.SetActive(true);
                player.Step(0f);
                hands.Step(0f);
                if (!onlyShown) hud.events.Add("The islands are at peace. Go wherever you like.", 10f);
            });
        }

        /// The card at the end shows.
        public void Ended()
        {
            if (onlyShown || data.war.ended) return;
            data.war.ended = true;
            Save();
        }

        bool toldBoat;
        float lampIn, hutsIn;
        HutLife[] huts = new HutLife[0];

        /// Near you the doors and torches of the huts glow at night, and what hangs from their roofs blows in the wind.
        void LiveHuts(float dt)
        {
            hutsIn -= dt;
            if (hutsIn <= 0f)
            {
                hutsIn = 2f;
                huts = FindObjectsByType<HutLife>();
            }
            foreach (var h in huts) if (h != null && (h.transform.position - cam.transform.position).sqrMagnitude < 90f * 90f) h.Set(day.Night, camps != null ? camps.clock : 0f);
        }

        /// The light of the fires and lanterns near you (and of your own shots) on the land.
        void Lights(float dt)
        {
            LiveHuts(dt);
            if (!toldBoat && !Overseas && Vector3.ProjectOnPlane(boat.beach - player.transform.position, Vector3.up).magnitude < 30f)
            {
                toldBoat = true;
                hud.events.Add("Your boat! From here you can sail to other islands.", 8f);
            }
            var you = player.transform.position;
            float Off(Vector3 p) => Vector3.ProjectOnPlane(p - you, Vector3.up).magnitude;
            Vector3 fire = fireAt;
            float near = Overseas ? 999f : Off(fireAt);
            bool other = false;
            foreach (var c in camps.all) if (Off(c.at) < near) (near, fire, other) = (Off(c.at), c.at, true);
            if (camps.town != null && Off(camps.town.at) < near) (near, fire, other) = (Off(camps.town.at), camps.town.at, true);
            if (shooting.since < 0.09f && !player.gunAway) Firelight.Shine(hands.muzzle.position, 11f, new Color(1.5f, 0.95f, 0.4f) * (1f - shooting.since / 0.09f));
            else if (other) Firelight.Shine(fire + Vector3.up * 0.9f, 20f, Firelight.Colour.linear * (Mathf.Lerp(0.25f, 2.2f, day.Night) * (1f + 0.09f * Mathf.Sin(camps.clock * 9.1f) + 0.07f * Mathf.Sin(camps.clock * 14.7f))));
            else if (Overseas) Firelight.Shine(you, 1f, Color.clear);
            lampIn -= dt;
            if (lampIn > 0f) return;
            lampIn = 0.4f;
            // (The torches by the doors of the huts, too.)
            var lights = day.Night > 0.02f ? camps.lamps.Concat(huts.Where(h => h != null && h.torches.Count > 0).Select(h => h.transform.TransformPoint(0f, 1.7f, 2.7f))) : camps.lamps;
            Firelight.Lamps(lights.OrderBy(Off).Take(Firelight.MostLamps).Select(p => new Vector4(p.x, p.y, p.z, 8f)).ToList(), Mathf.Max(0.12f, day.Night));
        }

        float ChiefHeight()
        {
            if (discovery != null) return discovery.ChiefHeight;
            var b = new GameObject("measure").AddComponent<CreatureBody>();
            b.Build(data.war.chief);
            float high = b.Height;
            CellAssets.Kill(b.gameObject);
            return high;
        }

        // ---------- Over the sea ----------

        public void OpenMap()
        {
            player.LetGo();
            hud.Used("map");
            hud.lessons.Mapped();
            map.Open(boat.Beside && !camps.Fighting);
        }

        /// Chosen on the map, beside the boat.
        public void SailTo(int island)
        {
            if (island == data.war.at || !boat.Beside || camps.Fighting) return;
            map.Close();
            player.LetGo();
            boat.Leave(island);
        }

        /// The other island is this same stage, begun again.
        public void Travel(int island, bool bySea = true)
        {
            gone = true;
            data.war.at = island;
            data.war.sailing = bySea;
            Save();
            StageHandoff.StoreWar(data, trial);
            MainMenu.Load(SceneName);
        }

        /// Off the boat, on your own feet.
        public void Landed()
        {
            player.gunAway = false;
            player.Stand(startAt, startFacing);
            Save();
        }

        void Sail(float dt)
        {
            player.LetGo();
            day.Step(dt, player.transform.position);
            camps.Step(dt);
            boat.Step(dt);
            gulls.Step(dt);
            if (gone) return;
            hands.gameObject.SetActive(!Sailing);
            hud.Step(dt);
        }

        /// The workbench stands near the start, behind you or at your side.
        void PlaceBench()
        {
            var at = startAt - Quaternion.Euler(0f, startFacing, 0f) * Vector3.forward * 3f;
            for (int i = 0; i < 180; i++)
            {
                float turn = 180f + (i % 15 + 1) / 2 * (i % 2 == 0 ? 15f : -15f), far = 2.6f + i % 90 / 15 * 0.7f;
                var p = Ground(startAt + Quaternion.Euler(0f, startFacing + turn, 0f) * Vector3.forward * far);
                if (!Free(p, 1.1f) || finder.InWall(p.x, p.z) || (p - fireAt).magnitude < 2.8f || Island.Normal(p.x, p.z).y < 0.93f || Folk.Exists(f => (f.at - p).magnitude < (i < 90 ? 3.2f : 1.7f)) || Targets.Exists(t => (t.at - p).magnitude < 2.2f)) continue;
                at = p;
                break;
            }
            bench = GunBody.Bench(transform, Colour);
            bench.SetPositionAndRotation(Ground(at), Quaternion.LookRotation(Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(startAt - at, Vector3.up))));
            foreach (float s in new[] { -0.45f, 0.45f })
            {
                var p = bench.TransformPoint(0f, 0f, s);
                island.obstacles.Add(new Island.Obstacle { at = new Vector2(p.x, p.z), radius = 0.45f, top = at.y + 0.85f, foot = at.y });
            }
            // (The others walk round it, and round the targets.)
            finder.Changed(at, 3f);
            foreach (var t in Targets) finder.Changed(t.at, 3f);
        }

        /// At a workbench of yours, and nobody is after you.
        public bool AtBench => Walking && fallen <= 0f && !camps.Fighting && (Near(bench.position) || NearBench(2.4f));
        bool Near(Vector3 p, float far = 2.4f) => Vector3.ProjectOnPlane(p - player.transform.position, Vector3.up).magnitude < far;
        /// One of your workbenches is this near: at home, in a camp you took, or in the town when it is yours or your friend.
        public bool NearBench(float far) => Near(bench.position, far) || camps.all.Exists(c => c.taken && Near(c.benchAt, far)) || camps.town != null && data.war.town.state != 0 && Near(camps.town.post.benchAt, far);

        /// Beaten: it gets dark.
        public void Fallen()
        {
            if (fallen > 0f) return;
            fallen = 1e-4f;
            hud.Quiet();
            camps.squad.PickUp();
            player.LetGo();
        }

        /// The next morning, at home. What you hadn't taken yet is as it was.
        void WakeUp()
        {
            bool carried = camps.squad.carriers.Count > 0;
            fallen = 0f;
            camps.Again();
            var missing = camps.squad.Arrive(new System.Random(Random.Range(0, int.MaxValue)));
            string how = (carried ? "Your squad carried you" : "You were beaten") + ", and you wake up at home. Try another way, or another gun.";
            string lost = missing.Count == 0 ? "" : (missing.Count == 1 ? missing[0] : string.Join(", ", missing.Take(missing.Count - 1)) + " and " + missing.Last()) + " didn't make it home. Take a camp, and somebody new will join you.";
            if (Overseas)
            {
                // All the way over the sea.
                if (lost != "") data.war.tell.Add(lost);
                data.war.tell.Add(how);
                hud.Dark();
                Travel(0, false);
                return;
            }
            player.gunAway = false;
            player.health = FirstPerson.Most;
            player.sinceHurt = 99f;
            player.blows.Clear();
            player.kick = 0f;
            player.Stand(startAt, startFacing);
            shooting.SetGun(data.war.Gun);
            day.time = Morning;
            day.Apply();
            hud.Dark();
            hud.events.Add(how, 10f);
            if (lost != "") hud.events.Add(lost, 14f, true);
            Save();
        }

        bool Clear(Vector3 p) => Free(p, 0.9f) && !finder.InWall(p.x, p.z) && (p - fireAt).magnitude > 2.4f && !Folk.Exists(f => (f.at - p).magnitude < 1.8f);

        void Walk(float dt)
        {
            if (Paused) return;
            if (Sailing) { Sail(dt); return; }
            if (view != null)
            {
                if (!view.Step(dt))
                {
                    view = null;
                    hands.gameObject.SetActive(true);
                    player.Step(0f);
                    hands.Step(0f);
                }
                gulls.Step(dt);
                hud.Step(dt);
                return;
            }
            if (player.mapPressed && fallen <= 0f && !hud.Talking) { OpenMap(); return; }
            player.mapPressed = false;
            if (fallen > 0f)
            {
                fallen += dt;
                player.LetGo();
                if (fallen >= DarkFor + (camps.squad.carriers.Count > 0 ? Squad.CarryFor : 0f)) WakeUp();
                if (gone) return;
            }
            // (While somebody talks to you, you stand still.)
            if (hud.Talking) { player.move = Vector2.zero; player.jumpPressed = player.shootPressed = player.aimHeld = player.shootHeld = player.hidePressed = player.squadPressed = player.punchPressed = player.givePressed = false; }
            if (player.usePressed && Use()) return;
            player.usePressed = false;
            if (player.squadPressed) camps.squad.Command();
            player.squadPressed = false;
            if (player.givePressed && camps.town != null && camps.town.TakesShells) { var (lines, then) = camps.town.GiveShells(); hud.Talk("Chief of the " + camps.town.Name, lines, then); }
            player.givePressed = false;
            day.Step(dt, player.transform.position);
            player.Step(dt);
            punch.Step(dt);
            shooting.Step(dt);
            foreach (var t in Targets) t.Step(dt);
            camps.Step(dt);
            boat.Step(dt);
            gulls.Step(dt);
            if (Carried) camps.squad.Carry(fallen - DarkFor, dt);
            hands.Step(dt);
            Lights(dt);
            if (discovery != null) discovery.Village(dt, player.transform.position);
            int hit = 0;
            foreach (var t in Targets) if (t.hits > 0) hit++;
            if (hit != TargetsHit && hit == Targets.Count) hud.events.Add("You hit every target!");
            TargetsHit = hit;
            hud.Step(dt);
            WaitForEnd(dt);
        }

        /// E: what there is to do where you are. True if you went to the workbench.
        bool Use()
        {
            player.usePressed = false;
            if (hud.Talking) hud.Next();
            else if (camps.AtFlag is Camp flag)
            {
                camps.Take(flag);
                if (!flag.taken) return false;
                player.LetGo();
                hands.gameObject.SetActive(false);
                view = new CampView(this, flag);
            }
            else if (camps.town != null && camps.town.CanTalk) { var (lines, then) = camps.town.Talk(); hud.Talk("Chief of the " + camps.town.Name, lines, then); }
            else if (camps.town != null && camps.town.AtDrum) camps.town.TakeDrum();
            else if (camps.hunt.AtBasket is Camp full) camps.hunt.Take(full);
            else if (AtBench) { OpenMaker(); return true; }
            else if (boat.Beside && !camps.Fighting) { OpenMap(); return true; }
            else if (camps.squad.AtHand is Squad.Member m) camps.squad.Change(m);
            return false;
        }

        /// How many different targets have been hit.
        public int TargetsHit { get; private set; }

        /// Out of the way of villagers and the fire.
        public Vector3 Aside(Vector3 p, float room)
        {
            void From(Vector3 at, float radius)
            {
                var d = new Vector2(p.x - at.x, p.z - at.z);
                if (d.sqrMagnitude >= radius * radius || p.y > at.y + 1.6f) return;
                d = (d.sqrMagnitude < 1e-6f ? Vector2.right : d.normalized) * radius;
                p = new Vector3(at.x + d.x, p.y, at.z + d.y);
            }
            foreach (var f in Folk) if (!f.hidden) From(f.at, room + 0.45f);
            foreach (var c in camps.roam) foreach (var s in c.soldiers) if (s.Standing) From(s.at, room + s.wide * 0.8f);
            foreach (var c in camps.all) if (!c.taken) foreach (var s in c.soldiers) if (s.Standing) From(s.at, room + s.wide * 0.8f);
            if (camps.town != null)
            {
                foreach (var s in camps.town.post.soldiers) if (s.Standing) From(s.at, room + s.wide * 0.8f);
                if (camps.town.raid != null) foreach (var s in camps.town.raid.soldiers) if (s.Standing) From(s.at, room + s.wide * 0.8f);
                if (camps.town.FriendsHere) foreach (var s in camps.town.friends.soldiers) if (s.Standing) From(s.at, room + s.wide * 0.8f);
                foreach (var f in camps.town.folk) if (!f.hidden) From(f.at, room + 0.4f);
            }
            foreach (var t in Targets) From(t.kind == RangeTarget.Kind.Slider ? t.thing.position : t.at, room + 0.2f);
            if (camps.landing != null && camps.landing.Ashore) foreach (var s in camps.landing.crew.soldiers) if (s.Standing) From(s.at, room + s.wide * 0.8f);
            if (!Overseas) From(fireAt, room + 0.75f);
            return p;
        }

        /// Somebody shot from here to there: whoever is near either end, or in between, jumps.
        public void Bang(Vector3 from, Vector3 to, float loud = 1f)
        {
            camps.Heard(from, to, loud);
            foreach (var f in Folk)
            {
                var m = f.at + Vector3.up * 0.8f;
                var on = from + Vector3.ClampMagnitude(Mathf.Max(0f, Vector3.Dot(m - from, (to - from).normalized)) * (to - from).normalized, (to - from).magnitude);
                if (((on - m).magnitude < 1.6f || (from - m).magnitude < 5f * loud) && f.since > 2f) f.since = 0f;
            }
        }

        /// Trodden grass, and nothing tall near the huts. (dt 0: only that.)
        public void Tidy(float dt)
        {
            foreach (var b in built.Take(12)) look.Keep(b, 3.6f);
            foreach (var f in Folk) look.Tread(f.at, 0.8f);
            if (Walking)
            {
                foreach (var t in Targets) look.Keep(t.at, t.kind == RangeTarget.Kind.Slider ? 2.6f : 0.7f);
                look.Keep(bench.position, 1.3f);
                camps.Tidy();
                look.Tread(player.transform.position, 0.45f);
            }
            look.Step(dt, Ground(cam.transform.position + Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized * (Walking ? 16f : 9f)), Walking || discovery != null && discovery.phase == Discovery.Phase.Blast ? 1f : 0f);
        }

        // ---------- Saving, and where it goes from here ----------

        public bool Save()
        {
            if (trial || !AutoSave.On) return false;
            data.stage = SceneName;
            return SaveGame.Write(data);
        }

        /// The discovery has been seen: from now on Continue shows what comes after it.
        public void Discovered()
        {
            if (data.war.discovered) return;
            data.war.discovered = true;
            Save();
        }

        public void ToMenu() => MainMenu.Load(MainMenu.SceneName);

        /// On to the modern war stage, many years later. (If the end was only shown, nothing of it is saved.)
        public void ToModern()
        {
            StageHandoff.StoreModern(data, trial || !data.war.ended);
            MainMenu.Load(StageHandoff.ModernScene);
        }

        string typed = "";

        public void TypeForCheck(char ch)
        {
            typed += char.ToLowerInvariant(ch);
            if (typed.Length > 16) typed = typed.Substring(typed.Length - 16);
            if (typed.EndsWith(EndCode) && Walking && !Overseas && !Making && !Paused && !Sailing && story == null && view == null && fallen <= 0f) { typed = ""; TellEnd(true); return; }
            if (typed.EndsWith(BoatsCode) && Walking && !Overseas && !Making && !Paused && !Sailing && story == null && view == null && fallen <= 0f && !camps.Fighting) { typed = ""; camps.landing.Begin(true); return; }
            if (typed.EndsWith(ModernWarStage.ModernWarGame.Code) && (Walking || Making || discovery != null && discovery.CardShowing) && !Paused) { typed = ""; StageHandoff.StoreModern(data, true); MainMenu.Load(StageHandoff.ModernScene); return; }
            if (typed.EndsWith(SpaceStage.SpaceStageGame.Code) && (Walking || Making || discovery != null && discovery.CardShowing) && !Paused) { typed = ""; StageHandoff.StoreSpace(data, true); MainMenu.Load(StageHandoff.SpaceScene); return; }
            if (typed.EndsWith(ModernWarStage.ModernWarGame.LiftCode) && (Walking || Making || discovery != null && discovery.CardShowing) && !Paused) { typed = ""; ModernWarStage.ModernWarGame.lifts = true; StageHandoff.StoreModern(data, true); MainMenu.Load(StageHandoff.ModernScene); return; }
            if (!typed.EndsWith(AgainCode) || !Walking && !Making && !discovery.CardShowing || Paused) return;
            typed = "";
            StageHandoff.StoreWar(data, true, true);
            MainMenu.Load(SceneName);
        }

        // (After a hitch nothing makes a big jump.)
        void Update()
        {
            if (Making)
            {
                MainMenu.FreeMouse();
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) maker.Finish();
            }
            else if (map != null && map.IsOpen)
            {
                MainMenu.FreeMouse();
                if (Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.mKey.wasPressedThisFrame)) map.Close();
            }
            else if (story != null) MainMenu.FreeMouse();
            else if (Walking)
            {
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    if (Paused) pause.Escape(); else pause.Open();
                }
                bool hold = !Paused && Application.isFocused;
                Cursor.lockState = hold ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = !hold;
                if (hold) player.ReadInput(); else player.LetGo();
            }
            Step(Mathf.Min(Time.deltaTime, 0.1f));
        }

        void OnDestroy()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput -= TypeForCheck;
            Firelight.Dark();
            Time.timeScale = 1f;
            AudioListener.pause = false;
            MainMenu.FreeMouse();
        }
    }
}

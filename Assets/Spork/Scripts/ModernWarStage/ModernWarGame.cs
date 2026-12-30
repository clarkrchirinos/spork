using System.Collections.Generic;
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
    /// Sets up and runs the modern war stage: seven islands in one sea, seen from above. You build cities, vehicles and boats, and win the
    /// cities of twelve others by force, trade or friendship, while they do the same with each other (specs/modern-war-stage.md).
    public class ModernWarGame : MonoBehaviour, IMakerHost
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
        /// Typing this here (or in the tribe or war stage) shows the ending at once and saves nothing (for testing).
        public const string LiftCode = "liftoff";
        /// This stage was opened only to see its ending.
        public static bool lifts;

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
        /// Your first city; and all you can build in (those you have founded and won, too; some may be lost again).
        public City city;
        public readonly System.Collections.Generic.List<City> cities = new System.Collections.Generic.List<City>();
        City here;
        /// The city you are looking at: what the bar at the bottom and the panel at the top left are about.
        public City Here => here != null ? here : city;
        /// The middle of the city the camera is at, whoever it belongs to.
        public Vector3 HereAt => crowded != null ? crowded.at : Here.at;
        public Townsfolk folk;
        /// The people of another city, while you look at it.
        Townsfolk crowd;
        PretendWorld.City crowded;
        int crowdedRings;
        public Townsfolk Crowd => crowd;
        public Civs civs;
        public CityTools tools;
        public CitySounds sounds;
        public CityAir air;
        public Fleet fleet;
        public Raids raids;
        public Towns towns;
        public Mornings mornings;
        public VehicleOrders orders;
        /// Where vehicles are designed (made when it is first opened).
        public DesignMaker maker;
        public HouseMaker houseMaker;
        public readonly AutoSave autoSave = new AutoSave();
        /// Only to look at: nothing is saved.
        public bool trial;
        Gameplay.Finish finish;
        IslandCopy over;
        float shadowsBefore = -1f;

        /// For the checks: all the free places have a city, too.
        public static bool full;
        /// A new game begins with the opening and the lessons. (The checks, which want to begin at once, ask for it.)
        public static bool? tells;

        /// The story a new game begins with (null: it is over).
        public ModernOpening opening;
        public bool Telling => opening != null;
        /// Where the great ship is built (null: it is not time for it yet), and the ending, while it is on.
        public Shipyard yard;
        public ModernEnding ending;
        public bool Flying => ending != null;
        float yardIn;

        public bool Paused => pause != null && pause.IsOpen;
        public bool Making => maker != null && maker.IsOpen || houseMaker != null && houseMaker.IsOpen;
        public bool Has(HousePartDef d) => d.start || DesignParts.AllOpen || data.modern.parts.Contains(d.id);
        /// Do you have this part?
        public bool Has(DesignPartDef d) => d.start || DesignParts.AllOpen || data.modern.parts.Contains(DesignParts.WonBy(d));
        public Color Colour => TribeColours.All[Mathf.Clamp(data.war != null && data.war.version > 0 ? data.war.colour : 0, 0, TribeColours.All.Length - 1)];
        // (What the vehicle maker needs of this stage.)
        Camera IMakerHost.Eye => cam;
        int IMakerHost.Number => data.map;
        Light IMakerHost.Sun => day != null ? day.sun : null;
        List<Design> IMakerHost.Book(int kind) => data.modern.Book(kind);
        void IMakerHost.Sound(string name, float loud, float pause) => sounds.War(name, cam.transform.position, loud, pause);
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
            data.modern.Renew(Colour);
            for (int k = 0; k < 3; k++) if (data.modern.Book(k).Count == 0) data.modern.Book(k).Add(Design.Plain(k, Colour));
            foreach (var k in HouseDesign.Kinds)
                if (data.modern.House(k) == null) data.modern.houses.Add(new HouseBook { kind = (int)k, pages = { HouseDesign.Plain(k, Colour) } });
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
            civs = new Civs(this);
            city = City.Make(world, data.modern.cities[0], Colour);
            if (full) city.Fill(new System.Random(data.map));
            pretend = PretendWorld.Fill(world, Colour, full, city.name, civs.all, data.modern.places);
            city.place = pretend.cities[0];
            cities.Add(city);
            foreach (var s in data.modern.cities.GetRange(1, data.modern.cities.Count - 1))
            {
                var place = pretend.cities[s.place];
                var c = City.Make(world, s, place.real ? Colour : pretend.ColourOf(place.first), place.real ? null : place, false);
                c.place = place;
                cities.Add(c);
            }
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
            air = new GameObject("City air").AddComponent<CityAir>();
            air.Init(this);
            foreach (var c in cities) Watch(c);
            orders = VehicleOrders.Make(this);
            fleet = Fleet.Make(this);
            towns = new Towns(this);
            towns.Settle();
            raids = new Raids(this);
            raids.Settle();
            civs.Settle();
            if (first) Gifts();
            if (first && (tells ?? Application.isPlaying) && !full) (data.modern.opening, data.modern.lesson) = (1, 1);
            mornings = new Mornings(this, first);
            shadowsBefore = TribeStageGame.SetShadows(150f);
            hud = new GameObject("Modern HUD").AddComponent<ModernHud>();
            hud.Build(this);
            map = new GameObject("Sea map").AddComponent<SeaMap>();
            map.Build(this);
            pause = new GameObject("Pause").AddComponent<PausePanel>();
            pause.Build();
            pause.saveButton.interactable = !trial;
            pause.onSave = Save;
            pause.AddMore("Space", () => data.modern.ended && !trial, FlyOn);
            Greet(first);
            if (data.modern.lesson > 0) hud.lessons.Begin(data.modern.lesson - 1);
            if (data.modern.yard) yard = Shipyard.Of(this);
            Step(0f);
            if (Keyboard.current != null) Keyboard.current.onTextInput += Typed;
            if (lifts) { lifts = false; LiftOff(true); }
            else if (data.modern.opening == 1) Tell_();
            else if (data.modern.opening == 2) FirstVehicle();
        }

        // ---------- The great ship ----------

        /// The yard begins as soon as the whole sea is yours and there is a harbour.
        void Yards(float dt)
        {
            if (yard != null) { yard.Step(dt); return; }
            if (hud.goals.At < ModernGoals.Goal.Ship || (yardIn -= dt) > 0f) return;
            yardIn = 2f;
            yard = Shipyard.Of(this);
            if (yard == null) return;
            hud.events.Add("Together you want to do something nobody has done before: build a ship that flies to the stars. It is built <b>by the harbor</b>, and each people brings a piece of it.", 30f, false, yard.transform.position);
            view.LookAt(yard.transform.position, 70f);
            autoSave.Soon();
        }

        /// The ship flies, and with it this stage ends. only: just to see it; nothing of it is saved.
        public void LiftOff(bool only = false)
        {
            if (Flying || Telling || Making || mornings.CardShowing || !only && (yard == null || !yard.Ready)) return;
            tools.Cancel();
            orders.LetGo();
            orders.picked.Clear();
            hud.bar.CloseCards();
            map.Close();
            hud.canvas.enabled = false;
            // (The real one, if it isn't finished yet, is out of the way meanwhile.)
            bool own = yard != null && yard.Ready;
            if (yard != null && !own) yard.gameObject.SetActive(false);
            var from = own ? yard : Shipyard.Pretend(this);
            flown = only;
            ending = new GameObject("Ending").AddComponent<ModernEnding>();
            ending.Init(this, from, () =>
            {
                CellAssets.Kill(ending.gameObject);
                ending = null;
                if (!own) CellAssets.Kill(from.gameObject);
                if (yard != null) yard.gameObject.SetActive(true);
                TribeStageGame.SetShadows(150f);
                if (!only) view.LookAt(from.transform.position, 62f);
                view.Snap();
                hud.canvas.enabled = true;
                StepLook(0f);
            });
        }
        bool flown;

        /// The card of the ending is there: from now on this game has been to its end.
        public void Flown()
        {
            if (flown) return;
            data.modern.ended = true;
            Save();
        }

        /// No haze: this is out in space.
        public void OutOfTheAir() { if (finish != null) finish.sky.air = Vector4.zero; }

        /// On to the space stage, with everything you have. (This game is kept: from there one can come back.)
        public void FlyOn()
        {
            // (The ending shown by the word: then this is only to look at, too.)
            bool look = trial || !data.modern.ended;
            if (!look) Save();
            Gather();
            pause.Close();
            StageHandoff.StoreSpace(data, look);
            MainMenu.Load(StageHandoff.SpaceScene);
        }

        string typed = "";
        public void Typed(char ch)
        {
            if (Paused || Flying || Telling || Making) return;
            typed += char.ToLowerInvariant(ch);
            if (typed.Length > 16) typed = typed.Substring(typed.Length - 16);
            if (typed.EndsWith(LiftCode)) { typed = ""; LiftOff(true); }
            // (Only to look at. Your own game is saved first, and goes on from there; what is only played for a try comes along, too.)
            else if (typed.EndsWith(SpaceStage.SpaceStageGame.Code)) { typed = ""; Save(); Gather(); StageHandoff.StoreSpace(data, true); MainMenu.Load(StageHandoff.SpaceScene); }
        }

        // ---------- The opening ----------

        void Tell_()
        {
            Save();
            hud.canvas.enabled = false;
            opening = new GameObject("Opening").AddComponent<ModernOpening>();
            opening.Init(this, () =>
            {
                CellAssets.Kill(opening.gameObject);
                opening = null;
                (data.modern.opening, day.time) = (2, DayCycle.StartAt);
                day.Apply();
                view.LookAt(city.at, SeaCamera.StartDistance);
                view.Snap();
                hud.canvas.enabled = true;
                Tell();
                StepLook(0f);
                Save();
                FirstVehicle();
            });
        }

        /// You design your first land vehicle, and it drives out onto the square.
        void FirstVehicle() => ToMaker(done =>
        {
            if (maker == null) { maker = new GameObject("Vehicle maker").AddComponent<DesignMaker>(); maker.Init(this); }
            maker.OpenFirst(done);
        }, () =>
        {
            data.modern.opening = 0;
            var way = Quaternion.Euler(0f, 205f, 0f) * Vector3.forward;
            var from = fleet.ways.On(city.isle).Snap(city.at + way * 5f, 0);
            var v = fleet.Add(maker.Design.Clone(), from, 205f, 0);
            fleet.Send(new System.Collections.Generic.List<Vehicle> { v }, city.at + way * 14f);
            view.LookAt(city.at + way * 6f, SeaCamera.StartDistance);
            view.Snap();
            sounds.War("Cheer", city.at, 0.4f, 1f);
        });

        string CityName => string.IsNullOrWhiteSpace(data.creature.name) ? "Your city" : "City of the " + data.creature.name;

        /// A city can be built in from now on.
        public void Watch(City c) => c.onPart = Part;

        /// What the first war has brought you.
        void Gifts()
        {
            var (vehicle, boat) = civs.Gifts;
            if (vehicle) { var at = fleet.ways.On(city.isle).Snap(city.at + Vector3.back * 14f, 0); fleet.Add(Design.First(Colour), at, 180f, 0); }
            if (boat) fleet.Add(Design.BoatStarters(Colour)[0], fleet.ways.Afloat(city.at), 0f, 0);
        }

        /// The first few things to do, one after the other.
        void Greet(bool first)
        {
            if (trial) hud.events.Add("Only to look at: nothing is saved here.", 14f);
            if (city.streets.all.Count > 0 || data.modern.lesson > 0) return;
            if (first) hud.events.Add("Move with <b>W A S D</b>, turn with <b>Q</b> and <b>E</b>. Turn the mouse wheel to go far out, until you see the whole sea.", 24f);
            hud.events.Add("Many years later your village is a city. Press <b>Street</b> at the bottom, and pull a street out of the square.", 40f);
        }

        // ---------- Building ----------

        /// A street was laid.
        public void Laid(Streets.Street s)
        {
            sounds.Begin(s.way[s.way.Length / 2]);
            for (int i = 0; i < s.way.Length; i += 3) look.Land(s.way[i], 1.1f, 5f);
            if (!hud.lessons.On && Here == city && city.streets.all.Count == 1 && city.Count(CityKind.Home) == 0) hud.events.Add("Now press <b>Buildings</b>, and put a home beside your street.", 30f);
            autoSave.Soon();
        }

        /// A building was begun.
        public void Placed(City.Building b)
        {
            sounds.Begin(b.at);
            look.Land(b.at, b.Info.radius * 0.8f, 8f);
            if (Here != city || hud.lessons.On) { }
            else if (b.kind == CityKind.Home && city.Count(CityKind.Home) == 1 && city.Count(CityKind.Workshop) == 0)
                hud.events.Add("A <b>Workshop</b> makes 500 shells a second, and more if your people are happy. But nobody likes one right next door.", 30f);
            else if (b.kind == CityKind.Workshop && city.Count(CityKind.Workshop) == 1)
                hud.events.Add("Workshops are noisy. A <b>Joy place</b> makes people happier, and happy people work faster. Point at your city's name to see how they feel.", 30f);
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
        public void Tell()
        {
            foreach (var c in cities) if (c.changed) { c.changed = false; c.Plant(); }
            look.WearNone();
            foreach (var c in cities) if (c.isle == world.Yours) c.Wear(look);
            raids.Wear(look);
            towns.Wear(look);
            look.WearDone();
            folk.Lost();
            if (crowd != null) crowd.Lost();
            fleet.Settle();
            foreach (var t in towns.all) if (t.whole && t.progress <= 0f) t.place.flag.position = t.city.FlagAt;
        }

        /// Which city you look at: the nearest that is yours (or your first one, also while it is lost).
        void Look()
        {
            if (tools.Pulling) return;
            City best = null;
            float least = float.MaxValue;
            foreach (var c in cities)
            {
                if (c.owner != 0 && c != city) continue;
                float far = (c.at - view.focus).sqrMagnitude;
                if (far < least) (least, best) = (far, c);
            }
            if (best == Here) return;
            tools.Cancel();
            here = best;
        }

        /// The people of the city in view, if it isn't your first one.
        void Crowds(float dt, Vector3 eye)
        {
            Town near = null;
            if (view.distance < 190f) foreach (var t in towns.all) if (!t.First && (t.At - view.focus).sqrMagnitude < 90f * 90f && (near == null || (t.At - view.focus).sqrMagnitude < (near.At - view.focus).sqrMagnitude)) near = t;
            if (crowd != null && (near == null || near.place != crowded || crowdedRings != near.place.rings)) { CellAssets.Kill(crowd.gameObject); crowd = null; crowded = null; }
            if (near == null) return;
            if (crowd == null)
            {
                (crowded, crowdedRings) = (near.place, near.place.rings);
                crowd = near.whole ? Townsfolk.Make(near.city, data.creature, world.Height) : Townsfolk.Of(near.place, near.isle, pretend.CreatureOf(near.place.first), world.Height);
            }
            crowd.Step(dt, eye);
            if (crowded.statue == null && crowd.all.Count > 0)
            {
                if (crowd.model) pretend.Statue(crowded, crowd.all[0].far);
                else
                {
                    // (Your people walk about there, but the statue is of those who built the city.)
                    var go = new GameObject("model");
                    var body = go.AddComponent<Creature.CreatureBody>();
                    body.Build(crowded.first == 0 ? data.creature : pretend.CreatureOf(crowded.first));
                    var far = go.AddComponent<FarBody>();
                    far.Init(body);
                    pretend.Statue(crowded, far);
                    CellAssets.Kill(go);
                }
            }
            pretend.Near(crowded, dt, day.Night, look, view.focus, Here.old != crowded);
        }

        /// Shells a second of all your cities together.
        public int ShellsASecond() { int all = 0; foreach (var c in cities) if (c.owner == 0 && c.old == null) all += c.ShellsASecond(); foreach (var t in towns.Yours) all += t.ShellsASecond; return all; }

        /// Your own city belongs to somebody else for now: nothing can be built there.
        public void Lost_() { tools.Cancel(); hud.bar.CloseCards(); }

        /// The last one is lost.
        public void AllLost()
        {
            tools.Cancel();
            hud.bar.CloseCards();
            map.Close();
            orders.picked.Clear();
            mornings.Fallen();
        }

        // ---------- Vehicles ----------

        /// The yard has finished one.
        public void Built(Vehicle v)
        {
            if (v.Land) look.Land(v.at, 1.6f, 6f);
            if (v.Air && data.modern.flown++ == 0)
                hud.events.Add($"Your first aircraft, the <b>{v.design.name}</b>! It flies over sea and mountains, straight to where you send it. It is strong against vehicles on the ground, but towers and rattlers are dangerous for it. It can't take a city by itself: for the flag somebody has to stand on the ground.", 40f);
            else if (v.Boat && data.modern.boatsBuilt++ == 0)
                hud.events.Add($"Your first boat, the <b>{v.design.name}</b>! It is sent about like your vehicles. " + (v.n.carries > 0 ? "And it carries them: <b>right click</b> with your land vehicles on another island, and it fetches them by itself." : "One with a <b>deck</b> carries your land vehicles to other islands."), 40f);
            else if (v.Land && fleet.yours.Count == 1 && data.modern.raids == 0)
                hud.events.Add($"Your first <b>{v.design.name}</b>! Click it, or pull a box round several with the left button. Then <b>right click</b> where they should go, or on what they should attack." + (raids.LookoutStands ? $" The {pretend.peoples[raids.owner]} have a <b>lookout</b> on your island. Look at the sea map." : ""), 40f);
            autoSave.Soon();
        }

        /// One has fallen apart.
        public void Fell(Vehicle v)
        {
            string with = v.cargo.Count == 0 ? "" : v.cargo.Count == 1 ? " with the vehicle on it" : $" with {v.cargo.Count} vehicles on it";
            if (v.side == 0) { hud.events.Add(v.Air ? $"Your {v.design.name} is shot down. Its crew floats down and walks home." : v.Boat ? $"Your {v.design.name} has sunk{with}. Its crew swims home." : $"Your {v.design.name} is broken. Its crew runs home.", 8f, true); autoSave.Soon(); return; }
            if (v.helps) { hud.events.Add($"A vehicle of the {pretend.peoples[v.side]}, who came to help, is broken.", 8f, true); return; }
            // (Whoever defends a city of theirs is missed there. Whoever came to rob you should have stayed at home.)
            if (towns.all.Exists(t => t.guards.Contains(v))) civs.Did(Deed.Vehicles, v.side);
            int found = Mathf.RoundToInt(v.n.price * 0.3f);
            Shells += found;
            hud.events.Add(v.Air ? $"An aircraft of the {pretend.peoples[v.side]} falls out of the sky. You find {found} shells." : v.Boat ? $"A boat of the {pretend.peoples[v.side]} has sunk{with}. You find {found} shells." : $"A vehicle of the {pretend.peoples[v.side]} is broken. You find {found} shells.", 6f);
        }

        /// One was talked into going home.
        public void Swayed(Vehicle v) => hud.events.Add(v.side == 0 ? $"Your {v.design.name} doesn't want to fight any more." : $"A vehicle of the {pretend.peoples[v.side]} turns round and goes home in peace.", 8f, v.side == 0);

        /// To the maker, with this page of the book. The world stands still meanwhile.
        public void OpenMaker(int page, int kind = 0) => ToMaker(done =>
        {
            if (maker == null) { maker = new GameObject("Vehicle maker").AddComponent<DesignMaker>(); maker.Init(this); }
            maker.Open(page, done, kind);
        }, () => hud.bar.OpenVehicles(kind));

        /// To the maker with the great ship.
        public void OpenShipMaker(System.Action after) => ToMaker(done =>
        {
            if (maker == null) { maker = new GameObject("Vehicle maker").AddComponent<DesignMaker>(); maker.Init(this); }
            maker.Open(0, done, 3);
        }, after);

        /// The same for the buildings of a kind.
        public void OpenHouseMaker(CityKind kind) => ToMaker(done =>
        {
            if (houseMaker == null) { houseMaker = new GameObject("Building maker").AddComponent<HouseMaker>(); houseMaker.Init(this); }
            houseMaker.Open(kind, done);
        }, () => hud.bar.OpenBuildings());

        /// The hall is built anew, as it looks in the book now. Gives back why not; null: it is being built.
        public string NewHall(bool only = false)
        {
            var c = Here;
            var hall = c.Hall;
            var want = data.modern.House(CityKind.Hall).Chosen;
            if (hall == null || c.owner != 0) return "There is no hall of yours here.";
            if (!hall.Done) return "It is still being built.";
            if (JsonUtility.ToJson(want) == JsonUtility.ToJson(hall.design)) return want == null ? "First press Design, and make a hall of your own." : "The hall looks like that already.";
            if (!c.calm || c.hall < 0.99f) return "First the hall has to be whole, and nobody may attack.";
            int price = want?.Numbers().price ?? HouseDesign.Price(CityKind.Hall);
            if (Shells < price) return $"You need {price - Mathf.FloorToInt(Shells)} more shells.";
            if (only) return null;
            Shells -= price;
            Placed(c.Again(hall, want));
            return null;
        }

        void ToMaker(System.Action<System.Action> open, System.Action back)
        {
            if (Making || Flying) return;
            tools.Cancel();
            orders.LetGo();
            hud.bar.CloseCards();
            hud.canvas.enabled = false;
            float wide = cam.fieldOfView, near = cam.nearClipPlane, far = cam.farClipPlane;
            var (fog, from, to) = (RenderSettings.fog, RenderSettings.fogStartDistance, RenderSettings.fogEndDistance);
            var air = finish != null ? finish.sky.air : default;
            (cam.nearClipPlane, cam.farClipPlane) = (0.05f, 400f);
            (RenderSettings.fogStartDistance, RenderSettings.fogEndDistance) = (90f, 330f);
            if (finish != null) finish.sky.air = new Vector4(0.68f, 150f, 34f, 0f);
            Firelight.Dark();
            day.Show(0.22f);
            TribeStageGame.SetShadows(40f);
            open(() =>
            {
                (cam.fieldOfView, cam.nearClipPlane, cam.farClipPlane) = (wide, near, far);
                (RenderSettings.fog, RenderSettings.fogStartDistance, RenderSettings.fogEndDistance) = (fog, from, to);
                if (finish != null) finish.sky.air = air;
                day.Apply();
                hud.canvas.enabled = true;
                back();
                autoSave.Soon();
                Step(0f);
            });
        }

        // ---------- Saving ----------

        public bool Save()
        {
            if (trial || !AutoSave.On || mornings.CardShowing) return false;
            Gather();
            return SaveGame.Write(data);
        }

        /// Everything as it is now goes into the data.
        public void Gather()
        {
            var m = data.modern;
            (m.time, m.focus, m.yaw, m.distance) = (day.time, view.wantFocus, Mathf.Repeat(view.wantYaw, 360f), view.wantDistance);
            m.cities = cities.ConvertAll(c => c.ToSave());
            m.towns = towns.ToSave();
            civs.ToSave();
            fleet.ToSave(m);
            data.stage = SceneName;
        }

        // ---------- Every frame ----------

        public void Step(float dt)
        {
            air.Step(dt);
            if (Telling) { sounds.Step(dt); opening.Step(dt); return; }
            if (Flying) { sounds.Step(dt); ending.Step(dt); return; }
            if (Making) { if (maker != null && maker.IsOpen) maker.Step(dt); else houseMaker.Step(dt); sounds.Step(dt); return; }
            if (mornings.CardShowing) { mornings.Step(dt); view.Step(dt); StepLook(dt); return; }
            hud.Step(dt);
            map.Step();
            if (Paused) return;
            foreach (var c in cities) if (c.owner == 0) { float shells = c.Live(dt); if (c.old == null) Shells += shells; }
            if (cities.Exists(c => c.changed)) Tell();
            view.Step(dt);
            Look();
            day.Step(dt, view.focus);
            pretend.Step(dt, cam, view.distance);
            fleet.Step(dt, day.Night);
            raids.Step(dt);
            towns.Step(dt);
            if (mornings.CardShowing) return;
            civs.Step(dt);
            mornings.Step(dt);
            Yards(dt);
            orders.Step(dt);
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

        public void StepLook(float dt)
        {
            var eye = cam.transform.position;
            world.Show(eye);
            // The leaves and the thick grass belong to the island you are over.
            var here = world.Nearest(view.focus);
            if (here != over) look.leaves.Of((over = here).crowns);
            pretend.Tidy(look, view.focus);
            foreach (var c in cities)
            {
                bool near = c == Here;
                c.elsewhere = crowd != null && crowded != null && !crowded.real && !(c.old == crowded);
                if (near || (c.at - view.focus).sqrMagnitude < 260f * 260f) c.Step(dt, day.Night, look, view.focus, near);
                if (c.isle != world.Yours) c.Keep(look, view.focus);
            }
            folk.Step(dt, eye);
            Crowds(dt, eye);
            look.Step(dt, view.focus, LandLook.GrassFrom(view.distance));
            TribeStageGame.SetShadows(Mathf.Clamp(view.distance * 1.5f, 150f, 520f));
            // The haze over the land is for looking along it: from high up there is less and less of it.
            if (finish != null) finish.sky.air = new Vector4(Mathf.Lerp(0.68f, 0.3f, view.Far), Mathf.Lerp(150f, 1500f, view.Far), Mathf.Lerp(34f, 60f, view.Far), 0f);
        }

        // ---------- Keys and mouse ----------

        public void HomeKey() => view.LookAt(city.owner == 0 || !System.Linq.Enumerable.Any(towns.Held) ? Home : System.Linq.Enumerable.First(towns.Held).At, SeaCamera.CityDistance);
        /// Space: to the last thing that happened somewhere.
        public void EventKey() { if (hud.events.Where is Vector3 at) view.LookAt(at, Mathf.Clamp(view.wantDistance, 60f, 130f)); }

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
                if (kb.spaceKey.wasPressedThisFrame) { map.Close(); EventKey(); }
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) way.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) way.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) way.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) way.x -= 1f;
                bool keep = kb.ctrlKey.isPressed || kb.leftCommandKey.isPressed;
                for (int i = 1; i <= 9; i++) if (kb[Key.Digit1 + i - 1].wasPressedThisFrame) { if (keep) orders.Keep(i); else orders.Call(i); }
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
                bool free = tools.tool == CityTools.Tool.None, add = kb != null && kb.shiftKey.isPressed;
                if (free) orders.Point(ray, overUi); else orders.LetGo();
                if (mouse.leftButton.wasPressedThisFrame && !overUi) { hud.bar.CloseCards(); if (free) orders.Press(at); else tools.Press(); }
                if (free) { if (mouse.leftButton.wasReleasedThisFrame) orders.Release(at, add); else if (mouse.leftButton.isPressed) orders.Drag(at); }
                if (mouse.leftButton.wasReleasedThisFrame) tools.Release();
                // (The right button turns the view; only clicked, it sends the vehicles that are chosen, or lets go of what is in the hand.)
                if (mouse.rightButton.wasPressedThisFrame) dragged = 0f;
                if (turning) dragged += mouse.delta.ReadValue().magnitude;
                if (mouse.rightButton.wasReleasedThisFrame && dragged < 6f && !overUi && !(free && orders.Right(ray))) { tools.Cancel(); hud.bar.CloseCards(); }
                if (turning) view.Turn(mouse.delta.ReadValue().x * SeaCamera.DragTurn);
                else way += TribeStageGame.EdgeWay(mouse.position.ReadValue(), new Vector2(Screen.width, Screen.height));
                float scroll = mouse.scroll.ReadValue().y;
                if (!overUi && Mathf.Abs(scroll) > 0.01f) view.Zoom(scroll, scroll > 0f && world.Under(cam.ScreenPointToRay(mouse.position.ReadValue()), out var under) ? under : (Vector3?)null);
            }
            view.Pan(Vector2.ClampMagnitude(way, 1f), dt);
        }

        public void Escape()
        {
            if (mornings.CardShowing || Telling || Flying) return;
            if (Making) { if (maker != null && maker.IsOpen) maker.Finish(); else houseMaker.Finish(); }
            else if (map.IsOpen) map.Close();
            else if (Paused) pause.Escape();
            else if (hud.bar.CardsOpen) hud.bar.CloseCards();
            else if (tools.tool != CityTools.Tool.None) tools.Cancel();
            else if (hud.card.IsOpen) hud.card.Close();
            else if (orders.picked.Count > 0) orders.picked.Clear();
            else pause.Open();
        }

        void Update()
        {
            if (view == null) return;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Escape();
            if (Telling || Flying || Making || mornings.CardShowing) MainMenu.FreeMouse(); else if (!Paused) ReadInput(Time.deltaTime);
            // (After a hitch nothing makes a big jump.)
            Step(Mathf.Min(Time.deltaTime, 0.1f));
        }

        void OnDestroy()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput -= Typed;
            raids?.Clear();
            towns?.Clear();
            civs?.Clear();
            mornings?.Clear();
            if (shadowsBefore > 0f) TribeStageGame.SetShadows(shadowsBefore);
            if (waterMaterial != null && (waterMaterial.hideFlags & HideFlags.DontSaveInEditor) != 0) CellAssets.Kill(waterMaterial);
            MainMenu.FreeMouse();
        }
    }
}

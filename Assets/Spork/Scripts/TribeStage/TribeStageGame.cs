using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.Menu;
using Spork.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Spork.TribeStage
{
    /// Sets up and runs the tribe stage: the island, your village and its work, the strangers, the view from above and your
    /// orders. (The fights, the feast and the rest are added piece by piece.)
    public class TribeStageGame : MonoBehaviour
    {
        [Header("Shared with the other stages")]
        public Material partMaterial;
        public Material glowMaterial;
        public Material skinMaterial;
        public Material waterMaterial;
        public Material groundMaterial;

        /// Playing, the night of the first fire, or everybody is beaten. (More are added with the later pieces.)
        public enum Mode { Playing, FirstFire, Fallen, Ending }
        public Mode mode;
        public FirstFire firstFire;
        /// What is left of the creature's DNA, kept for the stage after this one.
        public int dna;
        public readonly AutoSave autoSave = new AutoSave();
        /// The friends that came along from the creature stage (null if there are none).
        public Village pack;
        public Island island;
        public WayFinder finder;
        public TribeCamera view;
        public Orders orders;
        public TribeHud hud;
        public PausePanel pause;
        public IdeasPage ideas;
        public Worksites sites;
        public Buildings buildings;
        public DayCycle day;
        public LandLook look;
        public Strangers strangers;
        public Fights fights;
        public FireParty party;
        public TribeEnding ending;
        public TribeSounds sounds;
        public TribeMusic music;
        /// The wild creatures that can be hunted: the shy and the calm ones.
        public readonly List<Member> prey = new List<Member>();
        const int CrowdNests = 12;
        public TribeWild wild;
        public SharedIsland shared;
        public VillageTrim trim;
        /// Your village, and everyone else's.
        public Village home;
        public readonly List<Village> villages = new List<Village>();
        /// Everybody of every village.
        public readonly List<Member> everyone = new List<Member>();

        public const string SceneName = StageHandoff.TribeScene;
        /// Typing this fills the island with as many creatures as there can ever be, to see how fast it runs (for testing).
        public const string CrowdCode = "crowd";
        /// Typing this brings the next raft at once, or fills the newest tribe's hearts (for testing).
        public const string LevelCode = "lvlup";
        /// Typing this has the strangers nearest to you raid you at once (for testing).
        public const string RaidCode = "grunt";
        /// Typing these brings the newest strangers to a feast at once: honest ones, or ones that betray you (for testing).
        public const string FeastCode = "feast", TrapCode = "trick";
        /// Typing this sends a giant to your village at once (for testing).
        public const string GiantCode = "stomp";
        /// Typing one of these settles all four tribes and starts that ending: all friends, none, or a mix (for testing).
        public static readonly string[] EndingCodes = { "gather", "march", "watch" };
        /// Typing this goes straight to the opening of the war stage, without saving anything (for testing).
        public const string WarCode = "spark";
        /// The most ways looked for in one step.
        public const int WaysPerStep = 1;
        /// At most this many creatures are drawn with all their parts: the nearest ones, and none further off than this (times
        /// their size). The others are drawn as one piece each (see FarBody).
        public const int MostNear = 24;
        public const float NearDistance = 48f;
        const float SortGap = 0.2f;
        /// Shadows reach further than in the other stages, as the view is from high up.
        public const float ShadowDistance = 150f;

        float clock, nextSort, shadowsBefore = -1f;
        int nextWay;
        readonly Plane[] planes = new Plane[6];
        readonly List<(float d, Member m)> order = new List<(float, Member)>();

        void Start()
        {
            // A saved game goes back to its own island, and so does the creature that has just found fire.
            var saved = SaveGame.TakePending(SceneName);
            var from = StageHandoff.TakeTribe();
            BuildWorld(saved != null ? saved.map : from.creature != null ? from.map : Island.UseNew(), saved != null ? saved.creature : from.creature);
            if (saved != null) LoadSave(saved);
            else
            {
                dna = from.dna;
                Begin(from.creature ?? CreatureDesign.Starter(), from.pack, true);
            }
            shadowsBefore = SetShadows(ShadowDistance);
        }

        /// Changes how far shadows reach, and returns how far they did before.
        public static float SetShadows(float distance)
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return -1f;
            float was = urp.shadowDistance;
            urp.shadowDistance = distance;
            return was;
        }

        /// Builds the stage on island number map (see Island.Map), for a tribe of this creature: what it eats decides which food
        /// there is.
        public void BuildWorld(int map, CreatureDesign creature = null)
        {
            Island.Use(map);
            TribeDiet.Set(creature);
            UI.UiKit.tribe = this;
            CellAssets.part = partMaterial;
            CellAssets.glow = glowMaterial;
            CreatureSkins.template = skinMaterial;
            var camera = Camera.main;
            CreatureStageGame.Atmosphere(camera);
            island = new GameObject("Island").AddComponent<Island>();
            island.Build(partMaterial, waterMaterial, groundMaterial);
            var at = new Vector3(Island.NestSpot.x, Island.Height(Island.NestSpot.x, Island.NestSpot.y), Island.NestSpot.y);
            finder = new WayFinder(island, at);
            view = camera.gameObject.AddComponent<TribeCamera>();
            view.Init(camera, at);
            // (Before there is any other lamp than the sun.)
            day = new GameObject("Day").AddComponent<DayCycle>();
            day.Init(camera, glowMaterial);
            Gameplay.Finish.On(camera, Gameplay.Finish.Kind.Land);
            look = LandLook.Make(camera, island);
            look.PlantFlowers();
            sites = new GameObject("Worksites").AddComponent<Worksites>();
            sites.Init(island, finder, at);
            buildings = new GameObject("Buildings").AddComponent<Buildings>();
            buildings.Init(this);
            sounds = new GameObject("Tribe sounds").AddComponent<TribeSounds>();
            sounds.Init(this);
            strangers = new GameObject("Strangers").AddComponent<Strangers>();
            strangers.Init(this);
            // (Before anything is built, so the nests are where they were.)
            wild = new GameObject("Wild creatures").AddComponent<TribeWild>();
            wild.Init(this);
            shared = new GameObject("Shared island").AddComponent<SharedIsland>();
            shared.Init(this);
            trim = new GameObject("Flags").AddComponent<VillageTrim>();
            trim.Init(this);
            fights = new GameObject("Fights").AddComponent<Fights>();
            fights.Init(this);
            party = new GameObject("Fire party").AddComponent<FireParty>();
            party.Init(this);
            music = new GameObject("Tribe music").AddComponent<TribeMusic>();
            music.Init(this);
            hud = new GameObject("HUD").AddComponent<TribeHud>();
            hud.Build(this);
            orders = new GameObject("Orders").AddComponent<Orders>();
            orders.Init(this);
            ideas = new GameObject("Ideas").AddComponent<IdeasPage>();
            ideas.Build(this);
            pause = new GameObject("Pause").AddComponent<PausePanel>();
            pause.Build();
            pause.onSave = Save;
            pause.AddMore("War stage", () => ending.seen && mode == Mode.Playing, () => { pause.Close(); ToWar(false); });
            firstFire = new GameObject("First fire").AddComponent<FirstFire>();
            firstFire.Init(this);
            ending = new GameObject("Ending").AddComponent<TribeEnding>();
            ending.Init(this);
            if (Keyboard.current != null) Keyboard.current.onTextInput += OnTyped;
        }

        public Village NewVillage(string name, Vector3 at, bool fire = true)
        {
            var v = new GameObject(name).AddComponent<Village>();
            v.Init(name, at, island, finder, fire);
            villages.Add(v);
            return v;
        }

        public Member Join(Village v, CreatureDesign design, Job job, bool chief = false, float size = 1f)
        {
            var m = v.Add(design, job, chief, size);
            everyone.Add(m);
            return m;
        }

        /// Takes a village and everybody in it off the island.
        public void RemoveVillage(Village v)
        {
            villages.Remove(v);
            everyone.RemoveAll(m => m.village == v);
            order.Clear();
            nextSort = 0f;
            CellAssets.Kill(v.gameObject);
        }

        /// What a new tribe has: fruit, wood (enough for the first hut), stone, shells, meat. (Plant eaters get fruit for the meat, and
        /// meat eaters the other way round.)
        static int[] FirstGoods => new[] { 14, Buildings.Of(BuildingKind.Hut).wood, 5, 5, 6, 0 };

        /// A new tribe by its fire: the chief and four others, and the friends that came along. fire: it starts with the night
        /// of the first fire, and nobody has a job yet; otherwise it is morning and they are at work.
        public void Begin(CreatureDesign creature, List<SpeciesEntry> friends = null, bool fire = false)
        {
            NewHome(FirstGoods);
            Join(home, creature, Job.None, true);
            var feeds = TribeDiet.Plants ? Job.Gatherer : Job.Hunter;
            foreach (var job in new[] { feeds, feeds, Job.Builder, Job.Guard }) Join(home, creature, fire ? Job.None : job);
            BringPack(friends);
            strangers.Begin(Random.Range(1, 1000000));
            wild.Begin(packKinds);
            if (fire) firstFire.Begin();
            else hud.Toast("This is your tribe. They know their jobs; you say what to build and who does what.", 8f);
            Step(0f);
        }

        void NewHome(params int[] goods)
        {
            home = NewVillage("Your village", new Vector3(Island.NestSpot.x, Island.Height(Island.NestSpot.x, Island.NestSpot.y), Island.NestSpot.y));
            home.StartLife(this, goods);
        }

        /// The pack lives by your fire, and fights beside your guards.
        void BringPack(List<SpeciesEntry> friends)
        {
            if (friends == null || friends.Count == 0) return;
            pack = NewVillage("Pack", home.at, false);
            pack.guests = this;
            foreach (var e in friends) Join(pack, e.design, Job.None, false, SpeciesLibrary.Scale(e.kind)).seed += 997;
            packKinds = friends;
        }

        List<SpeciesEntry> packKinds = new List<SpeciesEntry>();

        // ---------- Saving ----------

        /// Save (pause menu): the tribe, its village and what it knows, its creature, island and pack, and the time of day.
        public bool Save()
        {
            // (Until the first morning, the save from the hilltop is the one to go back to; and a tribe that fell isn't kept.)
            // (During the ending everybody is somewhere else. Once its card shows they are back.)
            if (mode != Mode.Playing && !(mode == Mode.Ending && ending.CardShowing)) return false;
            return SaveGame.Write(Everything());
        }

        /// The whole game as it is saved.
        SaveData Everything()
        {
            var s = new SaveData { stage = SceneName, map = Island.Map, creature = home.members[0].body.design.Clone(), dna = dna };
            var t = s.tribe = new TribeSave { lesson = hud.tutorial.Saved, ended = ending.seen, time = mode == Mode.Ending ? DayCycle.DawnAt : day.time, focus = view.wantFocus, turn = view.wantYaw, distance = view.wantDistance };
            home.SaveTo(t);
            strangers.SaveTo(t);
            t.graves.AddRange(fights.graves);
            // (A giant that is here comes again soon.)
            t.giantIn = wild.GiantHere ? 45f : Mathf.Max(1f, wild.next);
            // (What lies on the ground after a fight is in the store when the game is opened again.)
            foreach (var site in sites.all) if (site.work == Work.Dropped) t.goods[(int)site.good] = Mathf.Min(home.Limit, t.goods[(int)site.good] + site.much);
            t.pack.AddRange(packKinds);
            return s;
        }

        /// On to the war stage, with the chief, the whole village and the island. trial: only to look at, so it isn't saved.
        public void ToWar(bool trial)
        {
            var s = Everything();
            s.war = WarStage.WarSave.Of(home.Chief != null ? home.Chief.body.design : s.creature, home.colour);
            StageHandoff.StoreWar(s, trial);
            MainMenu.Load(StageHandoff.WarScene);
        }

        /// The modern war stage, only to look at.
        void ToModern()
        {
            var s = Everything();
            s.war = WarStage.WarSave.Of(home.Chief != null ? home.Chief.body.design : s.creature, home.colour);
            StageHandoff.StoreModern(s, true);
            MainMenu.Load(StageHandoff.ModernScene);
        }

        /// The space stage, only to look at.
        void ToSpace()
        {
            var s = Everything();
            s.war = WarStage.WarSave.Of(home.Chief != null ? home.Chief.body.design : s.creature, home.colour);
            StageHandoff.StoreSpace(s, true);
            MainMenu.Load(StageHandoff.SpaceScene);
        }

        /// Continue: carries on from a save.
        public void LoadSave(SaveData s)
        {
            var creature = s.creature ?? CreatureDesign.Starter();
            dna = s.dna;
            var t = s.tribe;
            if (t.lesson >= 0) hud.tutorial.Begin(t.version < 3 && t.lesson > 0 ? t.lesson + 1 : t.lesson);
            NewHome(t.goods);
            home.Restore(t, creature);
            BringPack(t.pack);
            if (t.version < 1) strangers.Begin(Random.Range(1, 1000000));
            else strangers.Restore(t);
            wild.Begin(packKinds);
            if (t.giantIn > 0f) wild.next = t.giantIn;
            foreach (var g in t.graves) fights.Put(g);
            day.time = t.time;
            ending.seen = t.ended;
            view.LookAt(t.focus, t.distance);
            view.wantYaw = t.turn;
            view.Snap();
            Step(0f);
            if (t.dreamt) hud.fight.Wake();
            else hud.Toast("Welcome back! " + creature.name + "'s tribe carries on where you saved.", 5f);
            if (ending.seen) hud.Event("The war stage is ready when you are: press Esc, then War stage.", 14f);
        }

        // ---------- The end of a tribe, and the dream ----------

        public const float FallenFor = 5.5f;
        float fallen;
        SaveData morning;

        /// Your chief is beaten and nobody else is left. The screen darkens; then it is the first morning again, on the same
        /// island and with the same creature. That is what is saved, right away.
        public void Fall()
        {
            if (mode != Mode.Playing) return;
            mode = Mode.Fallen;
            fallen = 0f;
            orders.Drop();
            orders.LetGo();
            buildings.Cancel();
            hud.strangers.Close();
            morning = FirstMorning();
            if (AutoSave.On) SaveGame.Write(morning);
        }

        SaveData FirstMorning()
        {
            var s = new SaveData { stage = SceneName, map = Island.Map, creature = home.Chief.body.design.Clone(), dna = dna };
            var t = s.tribe = new TribeSave { version = TribeSave.Now, dreamt = true, time = DayCycle.DawnAt, focus = home.at, distance = TribeCamera.StartDistance, goods = FirstGoods, strangers = strangers.AsNew() };
            for (int i = 0; i < 5; i++)
            {
                float a = i * 2.4f;
                var spot = home.at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Village.FireRing * 0.8f);
                if (!finder.Snap(spot, 6f, out spot)) spot = home.at;
                t.members.Add(new TribeSave.SavedMember { chief = i == 0, at = spot, yaw = 90f - a * Mathf.Rad2Deg + 180f });
            }
            t.pack.AddRange(packKinds);
            return s;
        }

        void StepFallen(float dt)
        {
            fallen += dt;
            hud.fight.ShowFallen(fallen / 2.5f);
            if (fallen < FallenFor || morning == null) return;
            var s = morning;
            morning = null;
            MainMenu.Load(SaveGame.Open(s));
        }

        /// Saves the game by itself now and then.
        public void StepAutoSave(float dt)
        {
            if (mode == Mode.Playing && !Paused && autoSave.Step(dt, Save) && !hud.ToastShowing) hud.Toast("Game saved", 1.5f);
        }

        void OnApplicationQuit()
        {
            if (AutoSave.On && home != null) Save();
        }

        /// As many creatures as there can ever be at once: 20 of yours, 26 strangers, 36 wild ones, 2 giants and a pack of 3.
        /// They are only here to be looked at.
        public void StandInCrowd()
        {
            if (crowded) return;
            crowded = strangers.off = true;
            var rnd = new System.Random(3);
            var design = home.members[0].body.design;
            while (home.members.Count < 20) Join(home, design, (Job)(1 + home.members.Count % 4));
            var landings = finder.Landings(TribeLibrary.PerGame);
            var tribes = TribeLibrary.Pick(landings.Count, rnd);
            for (int i = 0; i < landings.Count; i++)
            {
                var v = NewVillage(tribes[i].name, landings[i]);
                for (int k = 0; k < 5 + i; k++) Join(v, tribes[i].design, (Job)(1 + k % 4), k == 0);
            }
            var wild = SpeciesLibrary.All.FindAll(e => e.kind != CreatureKind.Giant);
            var giants = SpeciesLibrary.All.FindAll(e => e.kind == CreatureKind.Giant);
            for (int i = this.wild.nests.Count; i < CrowdNests && wild.Count > 0; i++)
            {
                var e = wild[i % wild.Count];
                var v = NewVillage(e.design.name, Somewhere(rnd), false);
                for (int k = 0; k < 3; k++) Join(v, e.design, Job.Builder, false, SpeciesLibrary.Scale(e.kind));
            }
            for (int i = this.wild.giants.Count; i < 2 && giants.Count > 0; i++)
                Join(NewVillage("giant", Somewhere(rnd), false), giants[i % giants.Count].design, Job.Hunter, false, SpeciesLibrary.Scale(CreatureKind.Giant));
            var three = NewVillage("pack", home.at + Vector3.right * 3f, false);
            for (int i = pack != null ? pack.members.Count : 0; i < 3 && wild.Count > 0; i++) Join(three, wild[(i * 5 + 1) % wild.Count].design, Job.None);
            nextSort = 0f;
        }

        /// The doors glow at night, and what hangs from the roofs blows in the wind.
        void LiveHuts()
        {
            float night = day.Night;
            void Live(Transform hut, float lit) { if (hut != null && hut.TryGetComponent<HutLife>(out var life)) life.Set(night * lit, clock); }
            if (home != null) foreach (var b in home.buildings) Live(b.model, b.Done ? 1f : 0f);
            foreach (var t in strangers.tribes) if (t.models != null) foreach (var m in t.models) Live(m, ending.Dark(t.village) ? 0f : 1f);
        }

        bool crowded;

        /// Some place on the island that can be walked to, not too near your village.
        Vector3 Somewhere(System.Random rnd, float within = 999f)
        {
            for (int tries = 0; tries < 500; tries++)
            {
                var p = new Vector3((float)rnd.NextDouble() * 2f - 1f, 0f, (float)rnd.NextDouble() * 2f - 1f) * Island.CoastRadius;
                if (Island.Out(p.x, p.z) < 0.85f && new Vector2(p.x - home.at.x, p.z - home.at.z).magnitude is > 45f and var far && far < within && Island.Depth(p.x, p.z) < 0f && finder.Snap(p, 6f, out var spot)) return spot;
            }
            return home.at;
        }

        public bool Paused => pause != null && pause.IsOpen || ideas != null && ideas.IsOpen || hud != null && hud.fight != null && hud.fight.Choosing;

        public void Step(float dt)
        {
            music.Step(dt);
            if (Paused) return;
            clock += dt;
            bool night = mode == Mode.FirstFire;
            if (mode == Mode.Ending) { StepEnding(dt); return; }
            if (night) firstFire.Step(dt);
            else { view.Step(dt); day.Step(dt, view.focus); }
            sites.Step(dt, view.Cam);
            if (mode == Mode.Playing)
            {
                home?.Step(dt);
                if (!hud.tutorial.HoldsStrangers) strangers.Step(dt);
                party.Step(dt);
                wild.Step(dt);
                shared.Step(dt);
                ending.Watch(dt);
            }
            LiveHuts();
            trim.Step(dt);
            buildings.Step(dt);
            wild.Return(dt);
            FindWays();
            GeometryUtility.CalculateFrustumPlanes(view.Cam, planes);
            if (clock >= nextSort) { nextSort = clock + SortGap; SortNear(); }
            // (Before the fire burns, the others wait in the dark.)
            bool waiting = mode == Mode.FirstFire && firstFire.phase < FirstFire.Phase.Flare;
            foreach (var m in everyone) if (!m.Gone && !(waiting && !m.chief)) m.Step(dt, Seen(m));
            if (mode == Mode.Fallen) StepFallen(dt);
            if (mode == Mode.Playing) fights.Step(dt);
            sounds.Step(dt, mode == Mode.Playing);
            if (dt > 0f) PushApart();
            StepLook(dt, waiting);
            if (mode == Mode.FirstFire) return;
            orders.Step(dt);
            hud.Step(dt, orders, view.Cam);
        }

        /// In the ending only the scene moves.
        void StepEnding(float dt)
        {
            ending.Step(dt);
            if (mode != Mode.Ending) return;
            LiveHuts();
            trim.Step(dt);
            GeometryUtility.CalculateFrustumPlanes(view.Cam, planes);
            if (clock >= nextSort) { nextSort = clock + SortGap; SortNear(); }
            sounds.Step(dt, false);
            StepLook(dt, false);
        }

        readonly List<Vector3> carriedLights = new List<Vector3>();
        readonly List<Vector4> lamps = new List<Vector4>();
        int wornFor = -1;

        /// The small lights of the night: every torch, and the fires that don't light up the whole village; nearest first.
        void Lights(float night)
        {
            lamps.Clear();
            if (night > 0.02f)
            {
                void Hut(Transform hut)
                {
                    if (hut == null || !hut.TryGetComponent<HutLife>(out var life)) return;
                    // (One light in front of the door for both torches.)
                    if (life.torches.Count == 2 && life.torches[0].gameObject.activeSelf) lamps.Add(Lamp((life.torches[0].position + life.torches[1].position) * 0.5f + hut.forward * 0.5f, 7.5f));
                    else if (life.lamp != null) lamps.Add(Lamp(life.lamp.transform.position, 6f));
                }
                Vector4 Lamp(Vector3 at, float reach) => new Vector4(at.x, at.y, at.z, reach * (1f + 0.05f * Mathf.Sin(clock * 9f + at.x)));
                if (home != null) foreach (var b in home.buildings) if (b.Done) Hut(b.model);
                if (strangers.FeastFire is Vector3 feast) lamps.Add(Lamp(feast, 14f));
                if (mode == Mode.Ending)
                {
                    carriedLights.Clear();
                    ending.Lamps(carriedLights);
                    foreach (var p in carriedLights) lamps.Add(Lamp(p, 6.5f));
                }
                var lit = mode == Mode.Ending ? ending.LightAt : strangers.NearestFire(view.focus, home != null ? home.at : view.focus);
                foreach (var t in strangers.tribes)
                {
                    if (t.village == null || !t.village.HasFire || ending.Dark(t.village)) continue;
                    if (t.models != null) foreach (var m in t.models) Hut(m);
                    if ((t.at - lit).sqrMagnitude > 1f) lamps.Add(Lamp(t.at + Vector3.up * 2f, 16f));
                }
                if (home != null && home.HasFire && (home.at - lit).sqrMagnitude > 1f) lamps.Add(Lamp(home.at + Vector3.up * 2f, 16f));
                var f = view.focus;
                float Far(Vector4 l) => (l.x - f.x) * (l.x - f.x) + (l.z - f.z) * (l.z - f.z);
                if (lamps.Count > Firelight.MostLamps) lamps.Sort((a, b) => Far(a).CompareTo(Far(b)));
            }
            Firelight.Lamps(lamps, night);
        }

        /// Bare earth round the fires and huts, and trodden ways between them. (Painted anew when something was built.)
        void WearEarth()
        {
            int now = 1 + shared.Laid * 7919;
            void Count(Vector3 at) => now = now * 31 + Mathf.RoundToInt(at.x * 7f + at.z * 13f);
            if (home != null && home.HasFire) { Count(home.at); foreach (var b in home.buildings) if (b.Done) Count(b.at); }
            foreach (var t in strangers.tribes) if (t.village != null && t.village.HasFire) { Count(t.at); foreach (var h in t.huts) Count(h); }
            if (now == wornFor) return;
            wornFor = now;
            look.WearNone();
            void Way(Vector3 from, Vector3 to)
            {
                // (Not quite straight.)
                var side = Vector3.Cross(Vector3.up, to - from) * 0.09f * Mathf.Sin(to.x * 3f + to.z);
                var mid = (from + to) * 0.5f + side;
                look.WearPath(from, mid, 1.25f, 0.9f);
                look.WearPath(mid, to, 1.25f, 0.9f);
            }
            if (home != null && home.HasFire)
            {
                look.Wear(home.at, 7.4f);
                foreach (var b in home.buildings)
                {
                    if (!b.Done) continue;
                    if (b.kind == BuildingKind.Wall)
                    {
                        // Out through the gates.
                        var wall = Buildings.WallOf(b);
                        foreach (float g in wall.gates) Way(home.at, home.at + new Vector3(Mathf.Cos(g), 0f, Mathf.Sin(g)) * (wall.radius + 3f));
                        continue;
                    }
                    if (b.kind != BuildingKind.Bridge) look.Wear(b.at, Buildings.Of(b.kind).radius + 0.9f);
                    if (b.kind != BuildingKind.Bridge) Way(home.at, b.at);
                }
            }
            foreach (var t in strangers.tribes)
            {
                if (t.village == null || !t.village.HasFire) continue;
                look.Wear(t.at, 7f);
                foreach (var h in t.huts) { look.Wear(h, StrangerHuts.Radius + 0.9f); Way(t.at, h); }
                // The way up from the shore, where they came from.
                Way(t.at, t.landing);
            }
            shared.Wear(look);
            look.WearDone();
        }

        /// Trodden grass, dust under feet, smoke over the fires. The villages have only short grass.
        void StepLook(float dt, bool waiting)
        {
            float night = day.Night, far = mode == Mode.FirstFire ? 0f : mode == Mode.Ending ? ending.Far : view.distance;
            // (Those nearest to the view come first: there is a limit.)
            foreach (var (_, m) in order)
            {
                if (m.Gone || m.aboard || waiting && !m.chief || look.treads.Count >= LandLook.MostTreads - 16) continue;
                look.Tread(m.Position, orders.picked.Contains(m) ? m.Radius * 1.9f : m.Radius * 1.4f);
                if (far < 60f) look.Walk(m, m.Position, m.Radius, false);
            }
            if (orders.MarkAt.HasValue) look.Tread(orders.MarkAt.Value, 2f);
            if (home != null)
            {
                foreach (var b in home.buildings) if (b.kind != BuildingKind.Bridge && !b.Done) look.Keep(b.at, Buildings.Of(b.kind).radius + 0.9f);
                look.Fire(home.at, home.HasFire ? home.burning : 0f, night, dt);
            }
            foreach (var t in strangers.tribes)
            {
                if (t.village == null || !t.village.HasFire) continue;

                look.Fire(t.at, t.village.burning, night, dt);
            }
            WearEarth();
            Lights(night);
            look.Step(dt, mode == Mode.FirstFire ? home.at : view.focus, LandLook.GrassFrom(far));
        }

        bool Seen(Member m) => GeometryUtility.TestPlanesAABB(planes, new Bounds(m.Middle, Vector3.one * (Mathf.Max(m.Radius, m.Height) * 2.5f)));

        /// Finds ways for those waiting for one: those you sent first, then the others in turn.
        void FindWays()
        {
            for (int k = 0; k < WaysPerStep; k++)
            {
                var m = home != null ? home.members.Find(o => o.WantsWay && (o.state == Member.State.Ordered || o.state == Member.State.Fighting)) : null;
                for (int i = 0; m == null && i < everyone.Count; i++)
                {
                    nextWay = (nextWay + 1) % everyone.Count;
                    if (everyone[nextWay].WantsWay && !everyone[nextWay].Gone) m = everyone[nextWay];
                }
                if (m == null) return;
                m.FindWay();
            }
        }

        /// The nearest creatures in view are drawn with all their parts, the rest as one piece.
        void SortNear()
        {
            order.Clear();
            var eye = view.Cam.transform.position;
            foreach (var m in everyone)
            {
                if (m.Gone) continue;
                float d = (m.Middle - eye).magnitude / Mathf.Max(1f, m.size);
                // (One that is near already stays so a little longer, so they don't flicker.)
                if (m.far.Near) d *= 0.93f;
                if (d < NearDistance && Seen(m)) order.Add((d, m));
                else m.far.Show(false);
            }
            order.Sort((a, b) => a.d.CompareTo(b.d));
            for (int i = 0; i < order.Count; i++) order[i].m.far.Show(i < MostNear);
        }

        /// They don't stand in each other: both step aside a little.
        void PushApart()
        {
            for (int i = 0; i < everyone.Count; i++)
            {
                var a = everyone[i];
                if (a.Gone || a.aboard) continue;
                var p = a.Position;
                for (int j = i + 1; j < everyone.Count; j++)
                {
                    var b = everyone[j];
                    if (b.Gone || b.aboard || a.InDance && b.InDance) continue;
                    var d = b.Position - p;
                    d.y = 0f;
                    // (In a fight they stand further apart, so they go all round the one they are after.)
                    // (Never so far that they can't reach a giant.)
                    float both = a.Radius + b.Radius, min = a.state == Member.State.Fighting && b.state == Member.State.Fighting ? Mathf.Min(both * 1.25f, both + 0.5f) : both * 0.75f, sq = d.sqrMagnitude;
                    if (sq >= min * min) continue;
                    float m = Mathf.Sqrt(sq);
                    // (Two at the very same spot: any way will do.)
                    var way = m > 1e-3f ? d / m : new Vector3(Mathf.Cos(i), 0f, Mathf.Sin(i));
                    // The bigger one gives way less.
                    float share = b.size / (a.size + b.size), push = (min - m) * 0.5f;
                    a.Nudge(-way * push * share);
                    b.Nudge(way * push * (1f - share));
                    p = a.Position;
                }
            }
        }

        // ---------- What to do next ----------

        /// One thing to aim for at a time, so there is always something to do.
        public string Goal()
        {
            var v = home;
            int huts = v.buildings.FindAll(b => b.kind == BuildingKind.Hut).Count, jobless = v.CountOf(Job.None), food = v.Count(Good.Food);
            var hut = Buildings.Of(BuildingKind.Hut);
            var store = Buildings.Of(BuildingKind.Store);
            if (strangers.tribes.Exists(t => t.Raiding) || strangers.Feasting != null) return strangers.Goal();
            if (wild.GiantAtYou) return "A giant is " + (wild.doing == TribeWild.Doing.Stamping ? "stamping on your village" : "coming") + "! Pick your fighters, then click the giant.";
            if (v.Hungry || food < 5) return "Food is running out! " + (TribeDiet.Plants ? "Send someone to a fruit tree, or make more gatherers." : "Send someone to hunt, or make more hunters.");
            if (jobless > 0) return jobless + (jobless == 1 ? " of your tribe has" : " of your tribe have") + " no job. " + (v.buildings.Exists(b => b.Done && WorkHuts.Is(b.kind)) ? "Pick them and click a hut for work, or click Tribe at the top left." : "Click Tribe at the top left, then + next to a job.");
            var site = v.buildings.Find(b => !b.Done);
            if (site != null) return "Your " + Buildings.Of(site.kind).name.ToLowerInvariant() + " is being built: " + Mathf.FloorToInt(site.progress * 100f) + "%.";
            var stone = v.stone;
            if (Mathf.Repeat(clock, 40f) < 20f && strangers.Goal() is string wish) return wish;
            if (!stone.Built)
            {
                var think = Buildings.Of(BuildingKind.Thinking);
                return v.Has(think.Price) ? "Build a thinking stone: press Build below, pick it, then click a spot near the fire." : "Get " + think.stone + " stone for a thinking stone. Builders break it off rocks.";
            }
            if (stone.lying.HasValue) return "Somebody is tinkering at the thinking stone: " + Mathf.FloorToInt(stone.progress * 100f) + "%.";
            if (stone.found.Count + stone.tried.Count == 0) return "Click the thinking stone, and try two things together.";

            bool full = v.members.Count + v.eggs.Count >= Village.MaxMembers;
            foreach (var kind in new[] { BuildingKind.Gathering, BuildingKind.Hunting, BuildingKind.Fishing })
            {
                if (!System.Linq.Enumerable.Any(Ideas.In(kind), v.Knows) || v.buildings.Exists(b => b.kind == kind)) continue;
                var work = Buildings.Of(kind);
                return v.Has(work.Price) ? "Build a " + work.name.ToLowerInvariant() + ": " + work.does + "." : "Get " + work.Costs + " for a " + work.name.ToLowerInvariant() + ": " + work.does + ".";
            }
            if (v.Stands(BuildingKind.Fishing) && v.CountOf(Job.Fisher) == 0 && Mathf.Repeat(clock, 60f) < 30f) return "Pick somebody and click the fishing hut: there is plenty of fish in the sea.";
            // (A little is left to eat.)
            if (!full && v.eggs.Count == 0 && food >= Village.EggFood + 5 && v.members.Count < 9) return "Lay an egg: it costs " + Village.EggFood + " food.";
            if (!full && !v.FreeBed && huts < 4)
                return v.Count(Good.Wood) < hut.wood ? "Get " + hut.wood + " wood for a hut (" + v.Count(Good.Wood) + " so far). Builders chop it." : "Build a hut: with a free bed, eggs hatch twice as fast.";
            if (!v.buildings.Exists(b => b.kind == BuildingKind.Store))
                return v.Has((Good.Wood, store.wood), (Good.Stone, store.stone)) ? "Build a store: it " + store.does + "." : "Get " + store.wood + " wood and " + store.stone + " stone for a store.";
            foreach (var kind in new[] { BuildingKind.Fishing, BuildingKind.Gathering, BuildingKind.Hunting, BuildingKind.Garden, BuildingKind.Bridge, BuildingKind.Wall })
                if (buildings.Locked(kind) == null && !v.buildings.Exists(b => b.kind == kind) && v.Has(Buildings.Of(kind).Price)) return "You can build a " + Buildings.Of(kind).name.ToLowerInvariant() + " now: " + Buildings.Of(kind).does + ".";
            if (stone.found.Count < Ideas.Count && v.Count(Good.Hide) == 0 && v.CountOf(Job.Hunter) == 0) return "Make somebody a hunter: they bring " + (TribeDiet.Meat ? "meat, and " : "") + "hides to try on the thinking stone.";
            if (stone.found.Count < Ideas.Count && Mathf.Repeat(clock, 60f) < 30f) return "You have " + stone.found.Count + " of " + Ideas.Count + " ideas. Try two more things on the thinking stone.";
            return full ? "Your tribe is as big as it can be. Well done!" : "Make your tribe grow: " + v.members.Count + " of " + Village.MaxMembers + ".";
        }

        // ---------- Buttons ----------

        public void PressEgg()
        {
            string why = home.NoEgg;
            bool warm = home.FreeBed;
            if (why == null) home.LayEgg();
            hud.Toast(why ?? (warm ? "An egg! It has a bed, so it hatches twice as fast." : "An egg! It hatches by the fire. (With a free bed it goes twice as fast.)"), 4f);
        }

        public void PressBuild(BuildingKind kind)
        {
            if (buildings.placing == kind) { buildings.Cancel(); return; }
            var info = Buildings.Of(kind);
            if (buildings.Locked(kind) is string locked) { hud.Toast(locked, 3f); return; }
            if (home.buildings.FindAll(b => b.kind == kind).Count >= info.most) { hud.Toast(Buildings.Enough(kind), 3f); return; }
            if (!home.Has(info.Price))
            {
                hud.Toast("A " + info.name.ToLowerInvariant() + " costs " + info.Costs + ".", 3f);
                return;
            }
            orders.LetGo();
            hud.menu.Close();
            buildings.Begin(kind);
            if (kind == BuildingKind.Wall)
            {
                view.LookAt(home.at, 62f);
                hud.Toast("The wall goes round your whole village. Click to build it there.", 6f);
                return;
            }
            if (kind != BuildingKind.Bridge) return;
            view.LookAt(new Vector3(Island.LakeSpot.x, 0f, Island.LakeSpot.y), 80f);
            hud.Toast("Move the pointer round the lake to turn the bridge, then click. (F goes back home.)", 7f);
        }

        /// One of the tricks: everyone picked does it.
        public void PressTrick(Trick t)
        {
            if (Paused || mode != Mode.Playing || !hud.fight.TricksShowing) return;
            if (!fights.Known(t)) hud.Toast("Nobody has thought of shields yet. Try things on the thinking stone.", 3f);
            else fights.Use(t);
        }

        /// The thinking stone was clicked, or the Ideas button or I pressed.
        public void OpenIdeas()
        {
            if (Paused || mode != Mode.Playing) return;
            if (!home.stone.Built)
            {
                hud.Toast(home.buildings.Exists(b => b.kind == BuildingKind.Thinking) ? "The thinking stone isn't finished yet. Builders work on it." : "Build a thinking stone first: press Build at the bottom.", 4f);
                return;
            }
            orders.LetGo();
            buildings.Cancel();
            ideas.Open();
        }

        public void PressJob(Job job, int by)
        {
            if (by > 0 && job == Job.Fisher && !home.Stands(BuildingKind.Fishing)) { hud.Toast("Fishers need a fishing hut.", 3f); return; }
            // With members picked, + is for them.
            var who = by > 0 ? orders.picked.FindAll(m => m.Fit && !m.chief && m.grown >= 1f) : null;
            if (who != null && who.Count > 0)
            {
                foreach (var m in who)
                {
                    m.becoming = null;
                    home.GiveJob(m, job);
                }
                hud.Toast((who.Count == 1 ? "The one you picked is a " : "The " + who.Count + " you picked are ") + job.ToString().ToLowerInvariant() + (who.Count == 1 ? " now." : "s now."), 3f);
                return;
            }
            if (home.Change(job, by)) return;
            hud.Toast(by > 0 ? "Everyone has a job already. Press - next to another job first." : "Nobody has that job.", 3f);
        }

        // ---------- Keys and mouse ----------

        bool toChief;
        float lastHomeKey = -9f;

        /// F: back to the village; pressed again soon after: to the chief.
        public void HomeKey()
        {
            toChief = clock - lastHomeKey < 6f && !toChief;
            lastHomeKey = clock;
            if (toChief && home.Chief != null) view.LookAt(home.Chief.Position, TribeCamera.ChiefDistance);
            else view.LookAt(home.at, TribeCamera.VillageDistance);
        }

        /// Esc: stops placing a building; lets go of whoever is picked; with nobody picked, the pause panel.
        public void Escape()
        {
            // (Holding any key skips the first fire. A chief on its knees needs an answer.)
            if (mode != Mode.Playing || hud.fight.Choosing) return;
            if (pause.IsOpen) pause.Escape();
            else if (ideas.IsOpen) ideas.Close();
            else if (buildings.placing.HasValue) buildings.Cancel();
            else if (hud.menu.IsOpen) hud.menu.Close();
            else if (hud.strangers.Open != null) hud.strangers.Close();
            else if (orders.picked.Count > 0) orders.Drop();
            else { orders.LetGo(); pause.Open(); }
        }

        /// The pointer at the edge of the screen moves the view that way.
        public static Vector2 EdgeWay(Vector2 pointer, Vector2 screen)
        {
            const float edge = 6f;
            if (pointer.x < 0f || pointer.y < 0f || pointer.x > screen.x || pointer.y > screen.y) return Vector2.zero;
            return new Vector2(pointer.x < edge ? -1f : pointer.x > screen.x - edge ? 1f : 0f, pointer.y < edge ? -1f : pointer.y > screen.y - edge ? 1f : 0f);
        }

        float turnHeld = -1f;
        /// How far one press of R turns a building that is being placed, and how fast it goes on while R is held.
        public const float TurnStep = 15f, TurnHeldRate = 120f;

        public void TurnKey(bool held, bool back, float dt)
        {
            if (!held || !buildings.CanTurn) { turnHeld = -1f; return; }
            float way = back ? -1f : 1f;
            if (turnHeld < 0f) { turnHeld = 0f; buildings.Turn(TurnStep * way); return; }
            if ((turnHeld += dt) > 0.3f) buildings.Turn(TurnHeldRate * dt * way);
        }

        void ReadInput(float dt)
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var way = Vector2.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) way.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) way.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) way.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) way.x -= 1f;
                if (kb.qKey.isPressed) view.Turn(TribeCamera.TurnRate * dt);
                if (kb.eKey.isPressed) view.Turn(-TribeCamera.TurnRate * dt);
                if (kb.fKey.wasPressedThisFrame) HomeKey();
                if (kb.hKey.wasPressedThisFrame) hud.ShowKeys(!hud.KeysOpen);
                if (kb.mKey.wasPressedThisFrame) hud.map.Toggle();
                if (kb.jKey.wasPressedThisFrame) hud.ShowJobs(!hud.JobsOpen);
                if (kb.bKey.wasPressedThisFrame) hud.menu.Toggle();
                TurnKey(kb.rKey.isPressed, kb.shiftKey.isPressed, dt);
                if (kb.digit1Key.wasPressedThisFrame) PressTrick(Trick.WarCry);
                if (kb.digit2Key.wasPressedThisFrame) PressTrick(Trick.ShieldsUp);
                if (kb.digit3Key.wasPressedThisFrame) PressTrick(Trick.Charge);
            }
            if (mouse != null && Application.isFocused)
            {
                bool overUi = UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
                bool turning = mouse.middleButton.isPressed || mouse.rightButton.isPressed;
                if (!orders.box.HasValue && !turning) way += EdgeWay(mouse.position.ReadValue(), new Vector2(Screen.width, Screen.height));
                if (turning) view.Turn(mouse.delta.ReadValue().x * TribeCamera.DragTurn);
                float scroll = mouse.scroll.ReadValue().y;
                // It comes closer to what the pointer is on.
                if (!overUi && Mathf.Abs(scroll) > 0.01f)
                    view.Zoom(scroll, scroll > 0f && LandCamera.GroundUnder(view.Cam.ScreenPointToRay(mouse.position.ReadValue()), out var under) ? under : (Vector3?)null);
                orders.ReadMouse(mouse, overUi);
            }
            view.Pan(Vector2.ClampMagnitude(way, 1f), dt);
        }

        string typed = "";

        void OnTyped(char ch) => TypeForCheck(ch);

        public void TypeForCheck(char ch)
        {
            if (Paused || mode != Mode.Playing) return;
            typed += char.ToLowerInvariant(ch);
            if (typed.Length > 16) typed = typed.Substring(typed.Length - 16);
            if (typed.EndsWith(LevelCode)) { typed = ""; strangers.LevelUp(); return; }
            if (typed.EndsWith(RaidCode))
            {
                typed = "";
                if (!strangers.tribes.Exists(strangers.StartRaid)) hud.Toast("Nobody can raid you now. (Type " + LevelCode + " to bring strangers.)", 4f);
                return;
            }
            if (typed.EndsWith(WarCode)) { typed = ""; ToWar(true); return; }
            if (typed.EndsWith(ModernWarStage.ModernWarGame.Code)) { typed = ""; ToModern(); return; }
            if (typed.EndsWith(SpaceStage.SpaceStageGame.Code)) { typed = ""; ToSpace(); return; }
            if (typed.EndsWith(ModernWarStage.ModernWarGame.LiftCode)) { typed = ""; ModernWarStage.ModernWarGame.lifts = true; ToModern(); return; }
            if (typed.EndsWith(GiantCode)) { typed = ""; wild.Test(); return; }
            for (int i = 0; i < EndingCodes.Length; i++)
            {
                if (!typed.EndsWith(EndingCodes[i])) continue;
                typed = "";
                strangers.SettleAll((TribeEnding.Kind)i);
                ending.Begin((TribeEnding.Kind)i, true);
                return;
            }
            if (typed.EndsWith(FeastCode) || typed.EndsWith(TrapCode))
            {
                strangers.TestFeast(typed.EndsWith(TrapCode));
                typed = "";
                return;
            }
            if (!typed.EndsWith(CrowdCode)) return;
            typed = "";
            StandInCrowd();
            hud.Toast(everyone.Count + " creatures are on the island now.");
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Escape();
            if (Keyboard.current != null && Keyboard.current.iKey.wasPressedThisFrame) { if (ideas.IsOpen) ideas.Close(); else OpenIdeas(); }
            if (!Paused && mode == Mode.Playing) ReadInput(Time.deltaTime);
            // (After a hitch nobody makes a big jump.)
            Step(Mathf.Min(Time.deltaTime, 0.1f));
            StepAutoSave(Time.deltaTime);
        }

        void OnDestroy()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput -= OnTyped;
            if (shadowsBefore > 0f) SetShadows(shadowsBefore);
            Firelight.Dark();
            MainMenu.FreeMouse();
        }
    }
}

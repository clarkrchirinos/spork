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
    /// Sets up and runs the war stage: the same island and village, on the evening after the tribe stage. So far there is only its
    /// opening (see Discovery); the rest is added piece by piece (specs/war-stage.md).
    public class WarStageGame : MonoBehaviour
    {
        [Header("Shared with the other stages")]
        public Material partMaterial;
        public Material glowMaterial;
        public Material skinMaterial;
        public Material waterMaterial;
        public Material groundMaterial;

        public const string SceneName = StageHandoff.WarScene;
        /// Typing this on the card shows the discovery again, without saving anything (for testing).
        public const string AgainCode = TribeStageGame.WarCode;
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
        public Discovery discovery;
        public Village home;
        public Color Colour => TribeColours.All[Mathf.Clamp(data.war.colour, 0, TribeColours.All.Length - 1)];
        public Vector3 fireAt;
        /// Where the hut of the discovery stands: in the place of the village's first hut.
        public Vector3 hutAt;
        public Quaternion hutTurn;
        /// There is a village to go back to.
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
            BuildWorld();
            discovery = new GameObject("Discovery").AddComponent<Discovery>();
            discovery.Init(this);
            discovery.Begin(data.war.discovered);
            // (Closing the game during the scene comes back to its start.)
            Save();
            if (Keyboard.current != null) Keyboard.current.onTextInput += TypeForCheck;
        }

        void BuildWorld()
        {
            Island.Use(data.map);
            UiKit.tribe = this;
            CellAssets.part = partMaterial;
            CellAssets.glow = glowMaterial;
            CreatureSkins.template = skinMaterial;
            cam = Camera.main;
            CreatureStageGame.Atmosphere(cam);
            island = new GameObject("Island").AddComponent<Island>();
            island.Build(partMaterial, waterMaterial, groundMaterial);
            fireAt = Ground(new Vector3(Island.NestSpot.x, 0f, Island.NestSpot.y));
            day = new GameObject("Day").AddComponent<DayCycle>();
            day.Init(cam, glowMaterial);
            day.time = Evening;
            look = LandLook.Make(cam);
            look.PlantFlowers();
            home = new GameObject("Your village").AddComponent<Village>();
            home.Init("Your village", fireAt, island, new WayFinder(island, fireAt), true);
            home.colour = data.war.colour;
            PlaceBuildings();
            WearEarth();
        }

        public Vector3 Ground(Vector3 p) => new Vector3(p.x, Island.Height(p.x, p.z), p.z);
        /// Dry ground with nothing on it.
        public bool Free(Vector3 p, float room) => Island.Depth(p.x, p.z) < -0.05f && !island.InObstacle(p + Vector3.up * 0.1f, room, out _);

        readonly List<Vector3> built = new List<Vector3>();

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
                    Buildings.WallModel(new VillageWall { at = b.at, radius = new Vector2(b.far.x - b.at.x, b.far.z - b.at.z).magnitude, gates = b.gates }, home.transform, Colour).position = b.at;
                    continue;
                }
                var model = Buildings.Model(kind, home.transform, Colour);
                if (kind == BuildingKind.Bridge)
                {
                    model.SetPositionAndRotation(b.at, Quaternion.LookRotation(b.far - b.at));
                    model.localScale = new Vector3(1f, 1f, (b.far - b.at).magnitude / Buildings.BridgeModel);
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
            look.Wear(fireAt, 7.4f);
            foreach (var b in built)
            {
                look.Wear(b, 4f);
                look.WearPath(fireAt, b, 1.25f, 0.9f);
            }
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
            home.Flicker(dt);
            look.Fire(fireAt, 1f, 0f, dt);
            discovery.Step(dt);
            Tidy(dt);
        }

        /// Trodden grass, and nothing tall near the huts. (dt 0: only that.)
        public void Tidy(float dt)
        {
            foreach (var b in built.Take(12)) look.Keep(b, 3.6f);
            foreach (var f in discovery.folk) look.Tread(f.at, 0.8f);
            look.Step(dt, Ground(cam.transform.position + cam.transform.forward * 9f), discovery.phase == Discovery.Phase.Blast ? 1f : 0f);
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

        /// Back to the tribe stage, with the village as it was left.
        public void ToVillage()
        {
            if (!HasVillage) return;
            data.stage = StageHandoff.TribeScene;
            if (!trial && AutoSave.On) SaveGame.Write(data);
            MainMenu.Load(SaveGame.Open(data));
        }

        string typed = "";

        public void TypeForCheck(char ch)
        {
            typed += char.ToLowerInvariant(ch);
            if (typed.Length > 16) typed = typed.Substring(typed.Length - 16);
            if (!typed.EndsWith(AgainCode) || !discovery.CardShowing) return;
            typed = "";
            StageHandoff.StoreWar(data, true, true);
            MainMenu.Load(SceneName);
        }

        // (After a hitch nothing makes a big jump.)
        void Update() => Step(Mathf.Min(Time.deltaTime, 0.1f));

        void OnDestroy()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput -= TypeForCheck;
            Firelight.Dark();
            MainMenu.FreeMouse();
        }
    }
}

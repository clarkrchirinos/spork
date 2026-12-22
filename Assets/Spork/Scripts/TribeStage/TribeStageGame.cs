using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Menu;
using Spork.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Spork.TribeStage
{
    /// Sets up and runs the tribe stage: the island, your village, the view from above and your orders. (So far: looking
    /// round, picking members and sending them. The village's work, the strangers and the rest are added piece by piece.)
    public class TribeStageGame : MonoBehaviour
    {
        [Header("Shared with the other stages")]
        public Material partMaterial;
        public Material glowMaterial;
        public Material skinMaterial;
        public Material waterMaterial;
        public Material groundMaterial;

        public Island island;
        public WayFinder finder;
        public TribeCamera view;
        public Orders orders;
        public TribeHud hud;
        public PausePanel pause;
        /// Your village, and everyone else's.
        public Village home;
        public readonly List<Village> villages = new List<Village>();
        /// Everybody of every village.
        public readonly List<Member> everyone = new List<Member>();

        public const string SceneName = "TribeStage";
        /// Typing this fills the island with as many creatures as there can ever be, to see how fast it runs (for testing).
        public const string CrowdCode = "crowd";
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
            BuildWorld(Island.UseNew());
            Begin(CreatureDesign.Starter());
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

        /// Builds the stage on island number map (see Island.Map).
        public void BuildWorld(int map)
        {
            Island.Use(map);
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
            hud = new GameObject("HUD").AddComponent<TribeHud>();
            hud.Build();
            orders = new GameObject("Orders").AddComponent<Orders>();
            orders.Init(this);
            pause = new GameObject("Pause").AddComponent<PausePanel>();
            pause.Build();
            // (There's nothing to save yet.)
            pause.saveButton.interactable = false;
            if (Keyboard.current != null) Keyboard.current.onTextInput += OnTyped;
        }

        Village NewVillage(string name, Vector3 at, bool fire = true)
        {
            var v = new GameObject(name).AddComponent<Village>();
            v.Init(name, at, island, finder, fire);
            villages.Add(v);
            return v;
        }

        Member Join(Village v, CreatureDesign design, Job job, bool chief = false, float size = 1f)
        {
            var m = v.Add(design, job, chief, size);
            everyone.Add(m);
            return m;
        }

        /// A new tribe by its fire: the chief and four others.
        public void Begin(CreatureDesign creature)
        {
            home = NewVillage("Your village", view.wantFocus);
            Join(home, creature, Job.None, true);
            foreach (var job in new[] { Job.Gatherer, Job.Gatherer, Job.Builder, Job.Guard }) Join(home, creature, job);
            Step(0f);
            hud.Toast("This is your tribe. Click one, then right click where it should go.", 7f);
        }

        /// As many creatures as there can ever be at once: 20 of yours, 26 strangers, 36 wild ones, 2 giants and a pack of 3.
        /// They are only here to be looked at.
        public void StandInCrowd()
        {
            if (villages.Count > 1) return;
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
            for (int i = 0; i < 12 && wild.Count > 0; i++)
            {
                var e = wild[i % wild.Count];
                var v = NewVillage(e.design.name, Somewhere(rnd), false);
                for (int k = 0; k < 3; k++) Join(v, e.design, Job.Builder, false, SpeciesLibrary.Scale(e.kind));
            }
            for (int i = 0; i < 2 && giants.Count > 0; i++)
                Join(NewVillage("giant", Somewhere(rnd), false), giants[i % giants.Count].design, Job.Hunter, false, SpeciesLibrary.Scale(CreatureKind.Giant));
            var pack = NewVillage("pack", home.at + Vector3.right * 3f, false);
            for (int i = 0; i < 3 && wild.Count > 0; i++) Join(pack, wild[(i * 5 + 1) % wild.Count].design, Job.None);
            nextSort = 0f;
        }

        /// Some place on the island that can be walked to, not too near your village.
        Vector3 Somewhere(System.Random rnd)
        {
            for (int tries = 0; tries < 500; tries++)
            {
                var p = new Vector3((float)rnd.NextDouble() * 2f - 1f, 0f, (float)rnd.NextDouble() * 2f - 1f) * Island.CoastRadius;
                if (Island.Out(p.x, p.z) < 0.85f && (p - home.at).magnitude > 45f && Island.Depth(p.x, p.z) < 0f && finder.Snap(p, 6f, out var spot)) return spot;
            }
            return home.at;
        }

        public bool Paused => pause != null && pause.IsOpen;

        public void Step(float dt)
        {
            if (Paused) return;
            clock += dt;
            view.Step(dt);
            FindWays();
            GeometryUtility.CalculateFrustumPlanes(view.Cam, planes);
            if (clock >= nextSort) { nextSort = clock + SortGap; SortNear(); }
            foreach (var m in everyone) m.Step(dt, Seen(m));
            PushApart();
            orders.Step(dt);
            hud.Step(dt, orders, view.Cam);
        }

        bool Seen(Member m) => GeometryUtility.TestPlanesAABB(planes, new Bounds(m.Middle, Vector3.one * (Mathf.Max(m.Radius, m.Height) * 2.5f)));

        /// Finds ways for those waiting for one: those you sent first, then the others in turn.
        void FindWays()
        {
            for (int k = 0; k < WaysPerStep; k++)
            {
                var m = home != null ? home.members.Find(o => o.WantsWay && o.state == Member.State.Ordered) : null;
                for (int i = 0; m == null && i < everyone.Count; i++)
                {
                    nextWay = (nextWay + 1) % everyone.Count;
                    if (everyone[nextWay].WantsWay) m = everyone[nextWay];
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
                var p = a.Position;
                for (int j = i + 1; j < everyone.Count; j++)
                {
                    var b = everyone[j];
                    var d = b.Position - p;
                    d.y = 0f;
                    float min = (a.Radius + b.Radius) * 0.75f, sq = d.sqrMagnitude;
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

        /// Esc: lets go of whoever is picked; with nobody picked, the pause panel.
        public void Escape()
        {
            if (pause.IsOpen) pause.Escape();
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
            }
            if (mouse != null && Application.isFocused)
            {
                bool overUi = UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
                if (!orders.box.HasValue && !mouse.middleButton.isPressed) way += EdgeWay(mouse.position.ReadValue(), new Vector2(Screen.width, Screen.height));
                if (mouse.middleButton.isPressed) view.Turn(mouse.delta.ReadValue().x * TribeCamera.DragTurn);
                if (!overUi) view.Zoom(mouse.scroll.ReadValue().y);
                orders.ReadMouse(mouse, overUi);
            }
            view.Pan(Vector2.ClampMagnitude(way, 1f), dt);
        }

        string typed = "";

        void OnTyped(char ch) => TypeForCheck(ch);

        public void TypeForCheck(char ch)
        {
            if (Paused) return;
            typed += char.ToLowerInvariant(ch);
            if (typed.Length > 16) typed = typed.Substring(typed.Length - 16);
            if (!typed.EndsWith(CrowdCode)) return;
            typed = "";
            StandInCrowd();
            hud.Toast(everyone.Count + " creatures are on the island now.");
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Escape();
            if (!Paused) ReadInput(Time.deltaTime);
            Step(Time.deltaTime);
        }

        void OnDestroy()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput -= OnTyped;
            if (shadowsBefore > 0f) SetShadows(shadowsBefore);
            MainMenu.FreeMouse();
        }
    }
}

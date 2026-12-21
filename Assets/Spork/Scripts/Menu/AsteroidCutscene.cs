using System.Collections.Generic;
using Spork.Cell;
using Spork.Gameplay;
using Spork.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Spork.Menu
{
    /// The opening cutscene (about 20 s): an asteroid streaks toward the planet, burns through the pink sky,
    /// splashes into the sea, sinks, cracks open, and the first cell floats out. Then the new-game screen opens.
    /// It runs in the cell stage scene, far away from the pool, with its own camera, before the world is shown.
    /// Like Courtship it goes in phases, and Step(dt) moves it on (so the batch checks can step through it).
    /// Holding any key or the mouse for SkipHold seconds skips to the end.
    public class AsteroidCutscene : MonoBehaviour
    {
        public enum Phase { None, Space, Approach, Entry, Impact, Sinking, Crack, Into, Done }

        /// When each phase ends (seconds from the start). The cutscene is Length seconds long.
        public const float SpaceEnd = 4f, ApproachEnd = 8f, EntryEnd = 10f, ImpactEnd = 12f, SinkEnd = 16f, CrackEnd = 19f, Length = 20f;
        /// How long the skip has to be held.
        public const float SkipHold = 1f;
        /// When the camera starts its drop under the water, the rock breaks, and the cell comes out.
        public const float DiveAt = 10.8f, BreakAt = 17.2f, CellAt = 17.45f;
        /// Where everything happens: far above the pool, out of sight of it.
        public static readonly Vector3 Origin = new Vector3(0f, 3000f, 0f);

        public const float PlanetRadius = 30f;
        public static readonly Vector3 PlanetAt = Vector3.zero;
        static readonly Vector3 GlintAt = new Vector3(-55f, 36f, -30f), EntryPoint = new Vector3(-13f, 17f, -4f);
        static readonly Vector3 SpaceCam0 = new Vector3(0f, 0f, -150f), SpaceCam1 = new Vector3(-4f, 2f, -140f);
        static readonly Vector3 FallFrom = new Vector3(-45f, 62f, 70f), Splashdown = new Vector3(0f, 0f, 25f);
        /// Where the rock comes to rest on the sea floor (and breaks).
        public static readonly Vector3 Bottom = new Vector3(0f, -27f, 25f);
        static readonly Vector3 SkyCam = new Vector3(0f, 7f, -40f), DiveCam = new Vector3(0f, -7f, -6f), FloorCam = new Vector3(0f, -22f, 6f);
        const float SeaFloor = -32f;
        /// Where each piece sits in the whole rock (picture space, -0.5 to 0.5), if the game does not say.
        static readonly Vector2[] PieceAt = { new Vector2(-0.2f, 0.18f), new Vector2(0f, -0.2f), new Vector2(0.2f, 0.05f) };
        static readonly float[] PieceSpin = { -70f, 85f, 40f };

        public static readonly Color SpaceDark = new Color(0.02f, 0.015f, 0.05f), PinkSky = new Color(0.86f, 0.42f, 0.74f),
            SeaBlue = new Color(0.16f, 0.42f, 0.86f), Deep = new Color(0.02f, 0.13f, 0.27f);
        static readonly Color Fire = new Color(2f, 0.55f, 0.15f, 1f);
        /// The glowing red stream behind the falling rock.
        public static readonly Color TrailRed = new Color(2.3f, 0.22f, 0.1f, 1f);
        /// The rings on the sea after the splash: how many, how far apart they start (s), and how long each lasts (s).
        public const int RippleCount = 7;
        public const float RippleGap = 0.13f, RippleLife = 3.2f, FoamLife = 2.2f;
        public readonly List<Transform> ripples = new List<Transform>();
        public Transform crown, foam;

        public Phase phase = Phase.None;
        public float clock;
        /// How long the skip has been held so far (0 when nothing is held).
        public float skipHeld;
        public bool skipped;

        public Camera cam;
        public PlanetView planet;
        public Transform asteroid, cracks, fireball, trail, glint, puff, plume, ripple, surface, seaFloor;
        public readonly Transform[] pieces = new Transform[3];
        public CellBody cell;
        public MenuSounds sounds;
        public Canvas canvas;
        public Image fade, flash, skipFill;
        public RectTransform skipBox;
        /// True while the camera is under the water.
        public bool underwater;

        Transform space, sea, sky;
        readonly List<Transform> land = new List<Transform>();
        Camera hidden;
        System.Action done;
        float scale;

        class Bit
        {
            public Transform t;
            public Vector3 v;
            public float life, size;
        }

        /// One puff of the dust cloud round the breaking rock: which way it drifts, how big it starts, how fast it turns.
        public class Dust
        {
            public Transform t;
            public Vector3 dir;
            public float size, spin, turn, shade;
        }

        /// How many puffs the dust cloud has, and how long it takes to settle.
        public const int DustPuffs = 22;
        public const float DustLife = 3f;
        public readonly List<Dust> dust = new List<Dust>();

        readonly List<Bit> drops = new List<Bit>(), bubbles = new List<Bit>();
        float bubbleDebt;
        readonly System.Random rng = new System.Random(3);

        bool savedFog;
        Color savedFogColor;
        float savedFogDensity;
        FogMode savedFogMode;
        Material savedSky;

        public bool Active => phase != Phase.None && phase != Phase.Done;

        static float S(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));
        float R() => (float)rng.NextDouble();

        /// The phase at a time in the cutscene.
        public static Phase PhaseAt(float t) =>
            t < SpaceEnd ? Phase.Space : t < ApproachEnd ? Phase.Approach : t < EntryEnd ? Phase.Entry : t < ImpactEnd ? Phase.Impact
            : t < SinkEnd ? Phase.Sinking : t < CrackEnd ? Phase.Crack : t < Length ? Phase.Into : Phase.Done;

        /// Sets the cutscene up. done runs when it ends (or is skipped to its end).
        CellStageGame game;

        public void Init(CellStageGame g, System.Action onDone)
        {
            game = g;
            done = onDone;
            transform.position = Origin;
            savedFog = RenderSettings.fog;
            savedFogColor = RenderSettings.fogColor;
            savedFogDensity = RenderSettings.fogDensity;
            savedFogMode = RenderSettings.fogMode;
            savedSky = RenderSettings.skybox;

            hidden = g.cam != null ? g.cam.Cam : Camera.main;
            var cgo = new GameObject("Cutscene camera");
            cgo.transform.SetParent(transform, false);
            cam = cgo.AddComponent<Camera>();
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 2500f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = SpaceDark;
            cam.depth = hidden != null ? hidden.depth + 1f : 1f;
            var data = cgo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            if (hidden != null) hidden.enabled = false;

            var flat = g.menuFlatMaterial;

            // ---- Space ----
            space = Child("Space");
            planet = new GameObject("Planet").AddComponent<PlanetView>();
            planet.transform.SetParent(space, false);
            planet.transform.localPosition = PlanetAt;
            planet.manual = true;
            planet.Build(g.planetMaterial, flat, PlanetRadius, 420, SpaceCam0 - PlanetAt, 600f);
            glint = MenuArt.Card("Glint", space, flat, MenuArt.Glint, new Color(2f, 1.8f, 1.6f, 0f), 2);

            // ---- The sea, from above and below ----
            sea = Child("Sea");
            sky = MenuArt.Card("Sky", sea, flat, MenuArt.Gradient(new Color(0.86f, 0.42f, 0.74f), new Color(1f, 0.82f, 0.9f)), Color.white, -100);
            sky.localPosition = new Vector3(0f, 600f, 1400f);
            sky.localScale = new Vector3(4200f, 1500f, 1f);
            foreach (var (at, size) in new[] { (new Vector3(-280f, 30f, 950f), new Vector2(460f, 60f)), (new Vector3(360f, 20f, 1100f), new Vector2(320f, 40f)) })
            {
                var hill = MenuArt.Card("Purple land", sea, flat, MenuArt.Hill, new Color(0.5f, 0.3f, 0.7f), -15);
                hill.localPosition = at;
                hill.localScale = new Vector3(size.x, size.y, 1f);
                land.Add(hill);
            }
            surface = MenuArt.BigCard("Sea surface", sea, flat, MenuArt.White, SeaBlue, -20);
            surface.localPosition = new Vector3(0f, 0f, 900f);
            surface.localRotation = Quaternion.Euler(90f, 0f, 0f);
            surface.localScale = new Vector3(5000f, 3000f, 1f);
            seaFloor = MenuArt.BigCard("Sea floor", sea, flat, MenuArt.White, new Color(0.32f, 0.42f, 0.44f), -25);
            seaFloor.localPosition = new Vector3(0f, SeaFloor, 25f);
            seaFloor.localRotation = Quaternion.Euler(90f, 0f, 0f);
            seaFloor.localScale = new Vector3(500f, 500f, 1f);
            plume = MenuArt.Card("Splash", sea, flat, MenuArt.Plume, new Color(0.9f, 0.97f, 1f, 0.95f), 6);
            crown = MenuArt.Card("Splash crown", sea, flat, MenuArt.Crown, new Color(0.92f, 0.98f, 1f, 0.85f), 7);
            foam = MenuArt.Card("Foam", sea, flat, MenuArt.Dot, Color.clear, -20);
            foam.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < RippleCount; i++)
            {
                var r = MenuArt.Card("Ripple " + (i + 1), sea, flat, MenuArt.Ring, Color.clear, -19);
                r.localRotation = Quaternion.Euler(90f, 0f, 0f);
                r.gameObject.SetActive(false);
                ripples.Add(r);
            }
            ripple = ripples[0];
            for (int i = 0; i < 46; i++)
                drops.Add(new Bit { t = MenuArt.Card("drop", sea, flat, MenuArt.Dot, new Color(0.85f, 0.95f, 1f, 0.9f), 5) });
            var bubbleMat = g.bubbleMaterial != null ? g.bubbleMaterial : flat;
            for (int i = 0; i < 90; i++)
                bubbles.Add(new Bit { t = MenuArt.Card("bubble", sea, bubbleMat, g.bubbleMaterial != null ? null : MenuArt.Dot, Color.white, 10) });

            // ---- The asteroid, its fire, its cracks and its pieces ----
            fireball = MenuArt.Card("Fireball", transform, flat, MenuArt.Dot, Fire, -1);
            trail = MenuArt.Card("Fire trail", transform, flat, MenuArt.Trail, TrailRed, -2);
            asteroid = MenuArt.Card("Asteroid", transform, g.asteroidMaterial != null ? g.asteroidMaterial : flat, g.asteroidMaterial != null ? null : MenuArt.Dot, Color.white, 0);
            // The cracks run along the seams between the pieces (made from the piece pictures), so it breaks where it cracked.
            cracks = MenuArt.Card("Glowing cracks", asteroid, flat, g.crackTexture != null ? (Texture)g.crackTexture : MenuArt.Cracks, new Color(2.6f, 0.95f, 0.3f, 0f), 1);
            cracks.localPosition = new Vector3(0f, 0f, -0.01f);
            for (int i = 0; i < 3; i++)
            {
                var m = g.pieceMaterials != null && i < g.pieceMaterials.Length && g.pieceMaterials[i] != null ? g.pieceMaterials[i] : null;
                pieces[i] = MenuArt.Card("Piece " + (i + 1), transform, m != null ? m : flat, m != null ? null : MenuArt.Dot, Color.white, 0);
                pieces[i].gameObject.SetActive(false);
            }
            puff = MenuArt.Card("Glow puff", transform, flat, MenuArt.Dot, new Color(2.6f, 1.8f, 1f, 0f), 3);
            // The dust cloud: soft puffs all round the rock, spreading out when it cracks.
            var dustRng = new System.Random(17);
            for (int i = 0; i < DustPuffs; i++)
            {
                float R() => (float)dustRng.NextDouble();
                var dir = new Vector3(R() * 2f - 1f, (R() * 2f - 1f) * 0.75f, (R() * 2f - 1f) * 0.6f);
                if (dir.sqrMagnitude < 0.05f) dir = Vector3.left;
                dust.Add(new Dust
                {
                    t = MenuArt.Card("dust", transform, flat, MenuArt.Dust, Color.clear, -2),
                    dir = dir.normalized * (0.55f + 0.45f * R()),
                    size = 2.2f + 2.4f * R(),
                    spin = R() * 360f,
                    turn = (R() - 0.5f) * 50f,
                    shade = 0.85f + 0.3f * R(),
                });
                dust[i].t.gameObject.SetActive(false);
            }

            // ---- The first cell: a real bare cell ----
            var cg = new GameObject("First cell");
            cg.transform.SetParent(transform, false);
            cell = cg.AddComponent<CellBody>();
            cell.Build(new CellDesign());
            // It comes out still: no swimming wiggle, no wobble (the body would animate itself every frame otherwise).
            cell.swim = 0f;
            cell.enabled = false;
            cg.SetActive(false);

            // ---- Sounds and the screen overlay ----
            sounds = new GameObject("Cutscene sounds").AddComponent<MenuSounds>();
            sounds.transform.SetParent(transform, false);
            sounds.musicFade = 0f;
            sounds.Build(true);

            var ui = new GameObject("Cutscene UI");
            ui.transform.SetParent(transform, false);
            canvas = UiKit.MakeCanvas(ui, 60);
            flash = UiKit.Box(canvas.transform, "Flash", new Color(1f, 1f, 1f, 0f));
            flash.rectTransform.Fill();
            fade = UiKit.Box(canvas.transform, "Fade", new Color(0f, 0f, 0f, 0f));
            fade.rectTransform.Fill();
            skipBox = UiKit.Rect("Hold to skip", canvas.transform).Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-330f, 34f), new Vector2(-36f, 118f));
            UiKit.Label(skipBox, "Hold to skip", 24, UiKit.Ink, TextAnchor.MiddleRight, FontStyle.Bold).rectTransform.offsetMax = new Vector2(-100f, 0f);
            var ring = UiKit.Box(skipBox, "Ring", new Color(0f, 0f, 0f, 0.45f), UiKit.Circle);
            ring.type = Image.Type.Simple;
            ring.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-84f, -42f), new Vector2(0f, 42f));
            skipFill = UiKit.Box(ring.transform, "Fill", UiKit.Accent, UiKit.Circle);
            skipFill.type = Image.Type.Filled;
            skipFill.fillMethod = Image.FillMethod.Radial360;
            skipFill.fillOrigin = (int)Image.Origin360.Top;
            skipFill.fillClockwise = true;
            skipFill.fillAmount = 0f;
            skipFill.rectTransform.Fill();
            var hole = UiKit.Box(ring.transform, "Hole", new Color(0.03f, 0.05f, 0.08f, 0.9f), UiKit.Circle);
            hole.type = Image.Type.Simple;
            hole.rectTransform.Fill(14f);
            skipBox.gameObject.SetActive(false);

            phase = Phase.Space;
            clock = 0f;
            Pose(0f, 0f);
        }

        Transform Child(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            return t;
        }

        void Update()
        {
            if (!Application.isPlaying || !Active) return;
            Step(Mathf.Min(Time.deltaTime, 0.1f), Held());
        }

        /// True while any key or mouse button is held down.
        static bool Held()
        {
            var kb = Keyboard.current;
            var m = Mouse.current;
            return (kb != null && kb.anyKey.isPressed) || (m != null && (m.leftButton.isPressed || m.rightButton.isPressed));
        }

        /// One frame, dt seconds long. held says whether the player is holding a key or the mouse (to skip).
        public void Step(float dt, bool held = false)
        {
            if (!Active) return;
            float before = clock;
            if (held && clock < CrackEnd)
            {
                skipHeld += dt;
                if (skipHeld >= SkipHold)
                {
                    // Straight to the end: the fade into the game. Nothing between here and there plays.
                    skipped = true;
                    skipHeld = 0f;
                    clock = before = CrackEnd;
                }
            }
            else skipHeld = 0f;
            clock += dt;
            Events(before, clock);
            phase = PhaseAt(clock);
            Pose(clock, dt);
            if (clock >= Length) Finish();
        }

        void Events(float from, float to)
        {
            bool Crossed(float at) => from < at && to >= at;
            if (sounds == null) return;
            if (Crossed(ApproachEnd)) sounds.Roar();
            if (Crossed(EntryEnd)) sounds.Impact();
            if (Crossed(BreakAt)) sounds.Crack();
        }

        /// Puts everything where it is at time t. dt moves the splash drops and bubbles on.
        void Pose(float t, float dt)
        {
            bool inSpace = t < ApproachEnd;
            space.gameObject.SetActive(inSpace);
            sea.gameObject.SetActive(!inSpace);
            if (inSpace) planet.Step(dt);

            Vector3 camPos, look, rock = GlintAt;
            float shake = 0f, rockSize = 2.4f;
            bool rockShown = true, fire = false;
            Vector3 fireDir = Vector3.down;
            float fireLen = 0f, fireWidth = 0f, fireGlow = 0f;

            if (t < SpaceEnd)
            {
                camPos = Vector3.Lerp(SpaceCam0, SpaceCam1, t / SpaceEnd);
                look = PlanetAt;
                rockShown = false;
            }
            else if (t < ApproachEnd)
            {
                float u = (t - SpaceEnd) / (ApproachEnd - SpaceEnd), s = Mathf.SmoothStep(0f, 1f, u);
                rock = Vector3.Lerp(GlintAt, EntryPoint, u * u);
                camPos = Vector3.Lerp(SpaceCam1, EntryPoint + new Vector3(12f, -8f, -38f), s);
                look = Vector3.Lerp(PlanetAt, rock, s);
                fire = true;
                fireDir = (EntryPoint - GlintAt).normalized;
                fireLen = 4f + 16f * u;
                fireWidth = 2.4f;
                fireGlow = 0.25f + 0.6f * u;
            }
            else if (t < EntryEnd)
            {
                float u = (t - ApproachEnd) / (EntryEnd - ApproachEnd);
                rock = Vector3.Lerp(FallFrom, Splashdown, Mathf.Pow(u, 1.3f));
                rockSize = 4f;
                camPos = SkyCam;
                look = Vector3.Lerp(rock, Splashdown, 0.45f);
                shake = Mathf.Lerp(0.1f, 0.7f, u);
                fire = true;
                fireDir = (Splashdown - FallFrom).normalized;
                fireLen = 26f + 12f * u;
                fireWidth = 5.5f;
                fireGlow = 0.9f;
            }
            else if (t < ImpactEnd)
            {
                float since = t - EntryEnd, dive = S(DiveAt, ImpactEnd, t);
                rock = Splashdown + Vector3.down * 5f * Mathf.Clamp01(since / 2f);
                rockSize = 4.5f;
                camPos = Vector3.Lerp(SkyCam, DiveCam, dive);
                look = Vector3.Lerp(Splashdown + Vector3.up * 3f, rock, dive);
                shake = 0.9f * Mathf.Exp(-since * 3f);
            }
            else if (t < SinkEnd)
            {
                float u = (t - ImpactEnd) / (SinkEnd - ImpactEnd), k = 1f - (1f - u) * (1f - u);
                rock = Vector3.Lerp(Splashdown + Vector3.down * 5f, Bottom, k);
                rockSize = 6f;
                camPos = Vector3.Lerp(DiveCam, FloorCam, Mathf.SmoothStep(0f, 1f, u));
                look = rock;
            }
            else
            {
                rock = Bottom;
                rockSize = 6f;
                camPos = FloorCam;
                look = Bottom;
                if (t < BreakAt)
                {
                    float c = Mathf.InverseLerp(SinkEnd, BreakAt, t);
                    rock += new Vector3(Mathf.PerlinNoise(t * 30f, 1f) - 0.5f, Mathf.PerlinNoise(2f, t * 30f) - 0.5f, 0f) * 0.3f * c;
                    shake = 0.12f * c;
                }
                else rockShown = false;
            }

            // The camera, with a little shake.
            var shakeOff = new Vector3(Mathf.PerlinNoise(t * 23f, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t * 23f) - 0.5f, 0f) * 2f * shake;
            var rot = Quaternion.LookRotation(look - camPos, Vector3.up);
            cam.transform.localPosition = camPos + rot * shakeOff;
            cam.transform.localRotation = rot;
            underwater = !inSpace && cam.transform.localPosition.y < 0f;
            Look(inSpace);

            // The asteroid always faces the camera, turning slowly as it tumbles.
            scale = rockSize;
            asteroid.gameObject.SetActive(rockShown && !(inSpace == false && !underwater && rock.y < -0.5f));
            asteroid.localPosition = rock;
            asteroid.localScale = Vector3.one * rockSize;
            MenuArt.Face(asteroid, cam, t * (t < EntryEnd ? 40f : 6f));
            float crackK = t >= SinkEnd && t < BreakAt ? Mathf.InverseLerp(SinkEnd, BreakAt, t) : 0f;
            MenuArt.Tint(cracks, new Color(2.6f, 0.95f, 0.3f, crackK * crackK * (0.8f + 0.2f * Mathf.Sin(t * 30f))));

            // The far-off glint, then the fire trail.
            float g = t < SpaceEnd ? S(1.5f, 3.5f, t) : 1f - Mathf.Clamp01((t - SpaceEnd) * 2f);
            glint.gameObject.SetActive(inSpace && g > 0.01f);
            glint.localPosition = rock;
            glint.localScale = Vector3.one * 7f * g * (0.85f + 0.15f * Mathf.Sin(t * 9f));
            MenuArt.Tint(glint, new Color(2f, 1.8f, 1.6f, Mathf.Clamp01(g)));
            MenuArt.Face(glint, cam, t * 15f);
            trail.gameObject.SetActive(fire);
            fireball.gameObject.SetActive(fire || (t >= EntryEnd && t < EntryEnd + 0.3f));
            if (fire)
            {
                MenuArt.Streak(trail, transform.TransformPoint(rock), transform.TransformPoint(rock - fireDir * fireLen), fireWidth, cam);
                fireball.localPosition = rock;
                fireball.localScale = Vector3.one * rockSize * 2.2f;
                MenuArt.Tint(fireball, new Color(Fire.r, Fire.g, Fire.b, fireGlow));
            }
            else if (fireball.gameObject.activeSelf)
            {
                fireball.localPosition = Splashdown;
                fireball.localScale = Vector3.one * 20f;
                MenuArt.Tint(fireball, new Color(Fire.r, Fire.g, Fire.b, 1f - (t - EntryEnd) / 0.3f));
            }
            MenuArt.Face(fireball, cam);

            Splash(t, dt);
            Bubbles(t, dt, rock);
            Break(t);

            // The white flash at the impact, the fade at the end, and the skip circle.
            flash.color = new Color(1f, 1f, 1f, t >= EntryEnd ? 1f - S(EntryEnd, EntryEnd + 0.7f, t) : 0f);
            fade.color = new Color(0f, 0f, 0f, Mathf.InverseLerp(CrackEnd, Length, t));
            skipBox.gameObject.SetActive(skipHeld > 0f);
            skipFill.fillAmount = Mathf.Clamp01(skipHeld / SkipHold);

            // The music comes in gently and fades out at the end; the hum is space, the rumble is under the sea.
            if (sounds != null)
            {
                sounds.musicFade = S(0f, 3f, t) * (1f - Mathf.InverseLerp(CrackEnd, Length, t));
                sounds.humFade = S(0f, 1.5f, t) * (1f - S(ApproachEnd, ApproachEnd + 1f, t));
                sounds.rumbleFade = t < EntryEnd + 0.6f ? 0f : t < ImpactEnd ? S(EntryEnd + 0.6f, ImpactEnd, t)
                    : Mathf.Lerp(1f, 0.15f, S(ImpactEnd, SinkEnd, t)) * (1f - Mathf.InverseLerp(CrackEnd, Length, t));
                sounds.StepVolumes();
            }
        }

        /// Sky and fog: dark space, the pink sky over the sea, or deep blue water.
        void Look(bool inSpace)
        {
            if (inSpace)
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                RenderSettings.skybox = Cell.Sea.Look("SpaceSky");
                RenderSettings.fog = false;
                return;
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            sky.gameObject.SetActive(!underwater);
            foreach (var l in land) l.gameObject.SetActive(!underwater);
            seaFloor.gameObject.SetActive(underwater);
            MenuArt.Tint(surface, underwater ? new Color(0.45f, 0.72f, 0.95f, 0.6f) : SeaBlue);
            cam.backgroundColor = underwater ? Deep : PinkSky;
            RenderSettings.fog = underwater;
            if (underwater)
            {
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogDensity = 0.011f;
                RenderSettings.fogColor = Deep;
            }
        }

        /// The splash: a tall plume of water with a low, wide crown round its foot, a patch of white foam, rings
        /// spreading out over the sea one after another, and drops thrown up that fall back.
        void Splash(float t, float dt)
        {
            float since = t - EntryEnd;
            bool on = since >= 0f && t < SinkEnd;
            plume.gameObject.SetActive(on && since < 1.4f && !underwater);
            crown.gameObject.SetActive(on && since < 1.1f && !underwater);
            foam.gameObject.SetActive(on && since < FoamLife && !underwater);
            if (on)
            {
                var f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                var facing = Quaternion.LookRotation(f.sqrMagnitude > 1e-4f ? f : Vector3.forward, Vector3.up);
                float h = 28f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(since / 1.4f));
                plume.localPosition = Splashdown + Vector3.up * h * 0.5f;
                plume.localScale = new Vector3(11f + since * 6f, Mathf.Max(0.01f, h), 1f);
                plume.rotation = facing;
                float ch = 9f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(since / 1.1f));
                crown.localPosition = Splashdown + Vector3.up * ch * 0.5f + f.normalized * -0.5f;
                crown.localScale = new Vector3(20f + since * 22f, Mathf.Max(0.01f, ch), 1f);
                crown.rotation = facing;
                foam.localPosition = Splashdown + Vector3.up * 0.08f;
                foam.localScale = Vector3.one * (9f + since * 7f);
                MenuArt.Tint(foam, new Color(0.95f, 0.98f, 1f, 0.75f * (1f - Mathf.Clamp01(since / FoamLife))));
            }
            // The rings: one after another, each spreading a little slower than the one before and fading as it goes.
            for (int i = 0; i < ripples.Count; i++)
            {
                float age = since - i * RippleGap;
                bool show = on && !underwater && age >= 0f && age < RippleLife;
                ripples[i].gameObject.SetActive(show);
                if (!show) continue;
                ripples[i].localPosition = Splashdown + Vector3.up * (0.05f + i * 0.01f);
                ripples[i].localScale = Vector3.one * (5f + age * (30f - i * 3f));
                float a = (i == 0 ? 0.9f : 0.75f - i * 0.05f) * Mathf.Clamp01(age / 0.08f) * (1f - Mathf.Clamp01(age / RippleLife));
                MenuArt.Tint(ripples[i], new Color(1f, 1f, 1f, a));
            }
            // Throw the drops at the moment of impact.
            if (since >= 0f && since - dt < 0f)
                foreach (var d in drops)
                {
                    float a = R() * Mathf.PI * 2f, out_ = 4f + R() * 12f;
                    d.v = new Vector3(Mathf.Cos(a) * out_, 14f + R() * 20f, Mathf.Sin(a) * out_);
                    d.t.localPosition = Splashdown + new Vector3(Mathf.Cos(a), 0.5f, Mathf.Sin(a)) * 2f;
                    d.size = 0.6f + R() * 1.4f;
                    d.life = 2.5f;
                }
            foreach (var d in drops)
            {
                if (d.life > 0f)
                {
                    d.life -= dt;
                    d.v += Vector3.down * 30f * dt;
                    d.t.localPosition += d.v * dt;
                    if (d.t.localPosition.y < 0f) d.life = 0f;
                }
                bool show = d.life > 0f && !underwater;
                d.t.gameObject.SetActive(show);
                if (show)
                {
                    d.t.localScale = Vector3.one * d.size;
                    MenuArt.Face(d.t, cam);
                }
            }
        }

        /// Bubbles stream up from the sinking rock.
        void Bubbles(float t, float dt, Vector3 rock)
        {
            if (t >= ImpactEnd - 0.6f && t < SinkEnd - 0.5f)
            {
                bubbleDebt += dt * 26f;
                foreach (var b in bubbles)
                {
                    if (bubbleDebt < 1f) break;
                    if (b.life > 0f) continue;
                    bubbleDebt -= 1f;
                    b.life = 3f;
                    b.size = 0.3f + R() * 0.9f;
                    b.v = new Vector3((R() - 0.5f) * 2f, 6f + R() * 5f, (R() - 0.5f) * 2f);
                    b.t.localPosition = rock + new Vector3((R() - 0.5f) * scale * 0.7f, (R() - 0.2f) * scale * 0.4f, (R() - 0.5f) * 2f);
                }
                bubbleDebt = Mathf.Min(bubbleDebt, 3f);
            }
            foreach (var b in bubbles)
            {
                if (b.life > 0f)
                {
                    b.life -= dt;
                    var p = b.t.localPosition + b.v * dt;
                    p.x += Mathf.Sin(t * 6f + b.size * 9f) * dt * 1.5f;
                    b.t.localPosition = p;
                    if (p.y > -0.5f) b.life = 0f;
                }
                bool show = b.life > 0f && underwater;
                b.t.gameObject.SetActive(show);
                if (show)
                {
                    b.t.localScale = Vector3.one * b.size;
                    MenuArt.Face(b.t, cam);
                }
            }
        }

        /// The rock breaks: its pieces drift apart, a glow and a dust cloud puff out, and the first cell floats out toward the camera.
        void Break(float t)
        {
            bool broken = t >= BreakAt;
            float since = t - BreakAt, spread = 1f - Mathf.Exp(-Mathf.Max(0f, since) * 2.4f);
            for (int i = 0; i < 3; i++)
            {
                pieces[i].gameObject.SetActive(broken);
                if (!broken) continue;
                // Each piece starts where it sits in the whole rock (same size, same turn), then drifts outward, turning.
                var at = game != null && game.pieceCentres != null && i < game.pieceCentres.Length && game.pieceCentres[i] != Vector2.zero ? game.pieceCentres[i] : PieceAt[i];
                float turn = t * 6f;
                var flat = (Vector2)(Quaternion.Euler(0f, 0f, turn) * at);
                var camT = cam.transform;
                var outward = transform.InverseTransformDirection(camT.right * flat.x + camT.up * flat.y).normalized;
                var toCam = transform.InverseTransformDirection(-camT.forward);
                pieces[i].localPosition = Bottom + outward * 4f * spread + toCam * 0.6f * spread + Vector3.down * 0.8f * spread;
                pieces[i].localScale = Vector3.one * scale;
                MenuArt.Face(pieces[i], cam, turn + PieceSpin[i] * spread);
            }
            puff.gameObject.SetActive(broken && since < 0.7f);
            if (puff.gameObject.activeSelf)
            {
                puff.localPosition = Bottom;
                puff.localScale = Vector3.one * (4f + 16f * since / 0.7f);
                MenuArt.Tint(puff, new Color(2.6f, 1.8f, 1f, 1f - since / 0.7f));
                MenuArt.Face(puff, cam);
            }

            // The dust cloud: billows out from the rock as it cracks, drifts up a little and slowly thins away.
            var camL = cam.transform.localPosition;
            var away = (Bottom - camL).normalized;
            foreach (var d in dust)
            {
                bool show = broken && since < DustLife;
                d.t.gameObject.SetActive(show);
                if (!show) continue;
                float grow = 1f - Mathf.Exp(-since * 1.8f);
                d.t.localPosition = Bottom + d.dir * (1.2f + 6f * grow) + Vector3.up * 0.7f * since + away * 1.5f;
                d.t.localScale = Vector3.one * d.size * (0.6f + 1.9f * grow);
                float a = 0.62f * Mathf.Clamp01(since / 0.12f) * (1f - Mathf.SmoothStep(0f, 1f, since / DustLife));
                MenuArt.Tint(d.t, new Color(0.6f * d.shade, 0.56f * d.shade, 0.52f * d.shade, a));
                MenuArt.Face(d.t, cam, d.spin + d.turn * since);
            }

            bool out_ = t >= CellAt;
            cell.gameObject.SetActive(out_);
            if (!out_) return;
            var camLocal = cam.transform.localPosition;
            float k = S(CellAt, CrackEnd, t);
            var from = Bottom + (camLocal - Bottom).normalized * 0.8f;
            var to = Bottom + (camLocal - Bottom) * 0.55f;
            cell.transform.localPosition = Vector3.Lerp(from, to, k);
            cell.transform.localScale = Vector3.one * Mathf.SmoothStep(0.05f, 1f, Mathf.Clamp01((t - CellAt) / 0.4f));
            var towardCam = Vector3.ProjectOnPlane(camLocal - Bottom, Vector3.up);
            cell.transform.localRotation = Quaternion.LookRotation(towardCam.sqrMagnitude > 1e-4f ? towardCam : Vector3.back, Vector3.up) * Quaternion.Euler(35f, 0f, 0f);
        }

        /// Where things are, in the cutscene's own space (for checks).
        public Vector3 AsteroidAt => asteroid.localPosition;
        public Vector3 CameraAt => cam.transform.localPosition;

        /// How far apart the three pieces are, on average.
        public float PieceSpread()
        {
            float d = 0f;
            for (int i = 0; i < 3; i++) d += (pieces[i].localPosition - pieces[(i + 1) % 3].localPosition).magnitude;
            return d / 3f;
        }

        /// The end: the world comes back as it was, the cutscene goes, and done runs (the new-game screen opens).
        void Finish()
        {
            phase = Phase.Done;
            RenderSettings.fog = savedFog;
            RenderSettings.fogColor = savedFogColor;
            RenderSettings.fogDensity = savedFogDensity;
            RenderSettings.fogMode = savedFogMode;
            RenderSettings.skybox = savedSky;
            if (hidden != null) hidden.enabled = true;
            var d = done;
            done = null;
            d?.Invoke();
            CellAssets.Kill(gameObject);
        }
    }
}

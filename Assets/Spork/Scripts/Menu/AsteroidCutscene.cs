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
        /// Where the rock stops sinking, in deep open water (and breaks).
        public static readonly Vector3 Bottom = new Vector3(0f, -27f, 25f);
        static readonly Vector3 SkyCam = new Vector3(0f, 7f, -40f), DiveCam = new Vector3(0f, -7f, -6f), FloorCam = new Vector3(0f, -22f, 6f);
        /// How far each piece turns its hollow side toward the viewer, and how much it rolls meanwhile (degrees).
        const float PieceTurn = 34f;
        static readonly float[] PieceRoll = { 24f, -18f, -28f };
        /// The rock tumbles about this as it flies, and comes to rest the way it will break.
        static readonly Vector3 Tumble = new Vector3(0.75f, 0.5f, 0.35f).normalized;

        public static readonly Color SpaceDark = new Color(0.02f, 0.015f, 0.05f),
            Shallow = new Color(0.06f, 0.36f, 0.55f), Deep = new Color(0.025f, 0.17f, 0.32f);
        /// Under the water's surface, light from above; the low sun over the sea; and out in space, the sun the planet has too.
        static readonly Vector3 SunSea = new Vector3(-0.25f, 0.85f, 0.45f), SunDawn = new Vector3(0.62f, 0.55f, 0.5f), SunSpace = new Vector3(-0.6f, 0.55f, 0.55f);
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
        public Transform asteroid, fireball, trail, glint, puff, plume, ripple, surface;
        public readonly Transform[] pieces = new Transform[3];
        public CellBody cell;
        public MenuSounds sounds;
        public Canvas canvas;
        public Image fade, flash, skipFill;
        public RectTransform skipBox;
        /// True while the camera is under the water.
        public bool underwater;

        Transform space, sea, view;
        Material sky, water, seaMat, fireMat, capMat, rockMat, pieceMat;
        readonly Material[] splash = new Material[3];
        readonly List<Material> own = new List<Material>();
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

        readonly List<Bit> drops = new List<Bit>(), bubbles = new List<Bit>(), chips = new List<Bit>();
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

        CellStageGame game;

        /// Its own copy of a material, thrown away with the cutscene.
        Material Own(Material from)
        {
            var m = new Material(from);
            own.Add(m);
            return m;
        }

        void OnDestroy()
        {
            foreach (var m in own) CellAssets.Kill(m);
            own.Clear();
        }

        /// Sets the cutscene up. done runs when it ends (or is skipped to its end).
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
            sky = Cell.Sea.Look("DawnSky");
            water = Own(Cell.Sea.Look("SeaSky"));
            water.SetFloat("_Top", Origin.y);
            seaMat = Own(Cell.Sea.Look("DawnSea"));
            surface = MenuArt.BigCard("Sea surface", sea, seaMat, null, seaMat.GetColor("_BaseColor"), -20);
            surface.localPosition = new Vector3(0f, 0f, 1300f);
            surface.localRotation = Quaternion.Euler(90f, 0f, 0f);
            surface.localScale = new Vector3(6000f, 3400f, 1f);
            for (int i = 0; i < 3; i++)
            {
                splash[i] = Own(Cell.Sea.Look("Splash"));
                splash[i].SetFloat("_Kind", i);
            }
            plume = MenuArt.Card("Splash", sea, splash[0], null, Color.white, 6);
            crown = MenuArt.Card("Splash crown", sea, splash[1], null, Color.white, 7);
            foam = MenuArt.Card("Foam", sea, splash[2], null, Color.clear, -18);
            // Beams of light, specks and little bubbles, all round the camera.
            view = Child("Water round the camera");
            view.SetParent(cam.transform, false);
            foreach (var t in new[] { Cell.Sea.Beams(view, "SeaRays", 26, 60f), Cell.Sea.Specks(view, "SeaSpecks", 460, 40f), Cell.Sea.Specks(view, "SeaBubbles", 110, 40f, 8) })
            {
                var m = Own(t.GetComponent<Renderer>().sharedMaterial);
                m.SetFloat("_Top", Origin.y - 0.05f);
                if (m.HasProperty("_Length")) m.SetFloat("_Length", 46f);
                t.GetComponent<Renderer>().sharedMaterial = m;
            }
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

            // ---- The asteroid, its fire and its pieces ----
            fireMat = Own(Cell.Sea.Look("Fire"));
            capMat = Own(fireMat);
            capMat.SetFloat("_Head", 1f);
            fireball = MenuArt.Card("Fireball", transform, capMat, null, TrailRed, -1);
            trail = MenuArt.Card("Fire trail", transform, fireMat, null, TrailRed, -2);
            // (Its shape is worked out in the background while the scene is still out in space.)
            SpaceRock.Prepare();
            rockMat = Own(Cell.Sea.Look("Asteroid"));
            asteroid = SpaceRock.Make("Asteroid", transform, null, rockMat);
            // It breaks along the seams that glowed, into the same rock in three pieces, and a few chips.
            pieceMat = Own(rockMat);
            Light(pieceMat, SunSea, SeaLight, SeaShade);
            pieceMat.SetFloat("_Wet", 1f);
            for (int i = 0; i < 3; i++)
            {
                pieces[i] = SpaceRock.Make("Piece " + (i + 1), transform, null, pieceMat);
                pieces[i].gameObject.SetActive(false);
            }
            var chipRng = new System.Random(8);
            for (int i = 0; i < 16; i++)
            {
                float R() => (float)chipRng.NextDouble();
                float a = (i + R()) * Mathf.PI / 8f;
                var chip = SpaceRock.Make("chip", transform, SpaceRock.Chip, pieceMat);
                chip.gameObject.SetActive(false);
                chips.Add(new Bit { t = chip, v = new Vector3(Mathf.Cos(a), Mathf.Sin(a), R() - 0.5f) * (2.2f + 4.2f * R()), size = 0.22f + 0.6f * R() * R(), life = R() * 360f });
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

        static readonly Color SeaLight = new Color(0.75f, 1.12f, 1.25f), SeaShade = new Color(0.09f, 0.22f, 0.32f);

        /// Lights a rock: where the light is (as seen, z toward the viewer), its colour, and the light from all round.
        static void Light(Material rock, Vector3 from, Color sun, Color shade)
        {
            rock.SetVector("_Light", from);
            rock.SetColor("_Sun", sun);
            rock.SetColor("_Sky", shade);
        }

        bool shaped;

        void ShapeRock()
        {
            shaped = true;
            asteroid.GetComponent<MeshFilter>().sharedMesh = SpaceRock.Whole;
            for (int i = 0; i < 3; i++) pieces[i].GetComponent<MeshFilter>().sharedMesh = SpaceRock.Piece(i);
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
            if (!shaped && (t >= SpaceEnd || SpaceRock.IsReady)) ShapeRock();
            space.gameObject.SetActive(inSpace);
            sea.gameObject.SetActive(!inSpace);
            if (inSpace) planet.Step(dt);

            Vector3 camPos, look, rock = GlintAt;
            float shake = 0f, rockSize = 5f;
            bool rockShown = true, fire = false;
            Vector3 fireDir = Vector3.down;
            float fireLen = 0f, fireGlow = 0f;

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
                fireLen = 10f + 26f * u;
                fireGlow = 0.35f + 0.6f * u;
            }
            else if (t < EntryEnd)
            {
                float u = (t - ApproachEnd) / (EntryEnd - ApproachEnd);
                rock = Vector3.Lerp(FallFrom, Splashdown, Mathf.Pow(u, 1.3f));
                rockSize = 7f;
                camPos = SkyCam;
                look = Vector3.Lerp(rock, Splashdown, 0.45f);
                shake = Mathf.Lerp(0.1f, 0.7f, u);
                fire = true;
                fireDir = (Splashdown - FallFrom).normalized;
                fireLen = 62f + 24f * u;
                fireGlow = 1f;
            }
            else if (t < ImpactEnd)
            {
                float since = t - EntryEnd, dive = S(DiveAt, ImpactEnd, t);
                rock = Splashdown + Vector3.down * 5f * Mathf.Clamp01(since / 2f);
                rockSize = 6f;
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
            if (rockMat != null)
            {
                if (inSpace) Light(rockMat, SunSpace, new Color(1.7f, 1.5f, 1.35f), new Color(0.13f, 0.08f, 0.2f));
                else if (!underwater) Light(rockMat, SunDawn, new Color(1.6f, 1.15f, 0.95f), new Color(0.3f, 0.16f, 0.3f));
                else Light(rockMat, SunSea, SeaLight, SeaShade);
                // Red hot as it falls; the water cools it.
                rockMat.SetFloat("_Heat", t < EntryEnd ? fireGlow : 0.85f * (1f - S(EntryEnd + 0.8f, SinkEnd - 1.2f, t)));
                rockMat.SetVector("_HeatDir", OnScreen(fire ? fireDir : Vector3.down));
                rockMat.SetFloat("_Wet", underwater ? 1f : 0f);
                rockMat.SetFloat("_Crack", t >= SinkEnd && t < BreakAt ? Mathf.InverseLerp(SinkEnd, BreakAt, t) * (0.93f + 0.07f * Mathf.Sin(t * 30f)) : 0f);
            }

            // The asteroid tumbles as it falls, and turns slower and slower as it sinks.
            scale = rockSize;
            asteroid.gameObject.SetActive(rockShown && !(inSpace == false && !underwater && rock.y < -0.5f));
            asteroid.localPosition = rock;
            asteroid.localScale = Vector3.one * rockSize;
            asteroid.rotation = cam.transform.rotation * RockTurn(t);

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
                // The rock fills about this share of its card.
                float r = rockSize * 0.4f;
                MenuArt.Streak(trail, transform.TransformPoint(rock), transform.TransformPoint(rock - fireDir * fireLen), r * 6.2f, cam);
                foreach (var m in new[] { fireMat, capMat })
                {
                    m.SetFloat("_Rock", r);
                    m.SetFloat("_Clock", t);
                }
                fireMat.SetFloat("_Smoke", inSpace ? 0.35f : 1f);
                capMat.SetVector("_Dir", OnScreen(fireDir));
                fireball.localPosition = rock;
                fireball.localScale = Vector3.one * r * 6f;
                MenuArt.Tint(trail, new Color(TrailRed.r, TrailRed.g, TrailRed.b, Mathf.Clamp01(fireGlow * 1.2f)));
                MenuArt.Tint(fireball, new Color(TrailRed.r, TrailRed.g, TrailRed.b, fireGlow));
            }
            else if (fireball.gameObject.activeSelf)
            {
                fireball.localPosition = Splashdown;
                fireball.localScale = Vector3.one * 30f;
                capMat.SetFloat("_Rock", 5f);
                capMat.SetVector("_Dir", Vector4.zero);
                MenuArt.Tint(fireball, new Color(TrailRed.r, TrailRed.g, TrailRed.b, 1f - (t - EntryEnd) / 0.3f));
            }
            MenuArt.Face(fireball, cam);
            // Its light on the sea.
            var lightAt = transform.TransformPoint(rock);
            seaMat.SetVector("_Fire", new Vector4(lightAt.x, Mathf.Max(Origin.y + 1f, lightAt.y), lightAt.z, inSpace ? 0f : fire ? 2.2f : 3f * (1f - Mathf.Clamp01((t - EntryEnd) / 0.5f))));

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
            view.gameObject.SetActive(!inSpace && underwater);
            if (inSpace)
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                RenderSettings.skybox = Cell.Sea.Look("SpaceSky");
                RenderSettings.fog = false;
                return;
            }
            RenderSettings.skybox = underwater ? water : sky;
            RenderSettings.fog = underwater;
            if (underwater)
            {
                // Darker the deeper it goes.
                var c = Color.Lerp(Shallow, Deep, Mathf.InverseLerp(-2f, -22f, cam.transform.localPosition.y));
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogDensity = 0.013f;
                RenderSettings.fogColor = c;
                water.SetColor("_Water", c);
                water.SetColor("_Up", Color.Lerp(c, new Color(0.35f, 0.8f, 0.95f), 0.6f));
                water.SetColor("_Down", c * 0.5f);
            }
        }

        /// How the rock is turned at a time, as seen.
        static Quaternion RockTurn(float t) => Quaternion.AngleAxis(t < EntryEnd ? t * 62f : (1f - Mathf.InverseLerp(EntryEnd, BreakAt, t)) * (1f - Mathf.InverseLerp(EntryEnd, BreakAt, t)) * -150f, Tumble);

        /// Which way a direction in the cutscene points on the screen.
        Vector4 OnScreen(Vector3 dir)
        {
            var d = cam.transform.InverseTransformDirection(transform.TransformDirection(dir));
            return ((Vector2)d).normalized;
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
                foreach (var m in splash) m.SetFloat("_Age", since);
                var f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                var facing = Quaternion.LookRotation(f.sqrMagnitude > 1e-4f ? f : Vector3.forward, Vector3.up);
                float h = 32f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(since / 1.4f));
                plume.localPosition = Splashdown + Vector3.up * h * 0.5f;
                plume.localScale = new Vector3(17f + since * 9f, Mathf.Max(0.01f, h), 1f);
                plume.rotation = facing;
                float ch = 12f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(since / 1.1f));
                crown.localPosition = Splashdown + Vector3.up * ch * 0.5f + f.normalized * -0.5f;
                crown.localScale = new Vector3(20f + since * 22f, Mathf.Max(0.01f, ch), 1f);
                crown.rotation = facing;
                foam.localPosition = Splashdown + Vector3.up * 0.08f;
                foam.localScale = Vector3.one * (22f + since * 13f);
                MenuArt.Tint(foam, new Color(1f, 1f, 1f, 0.95f * (1f - Mathf.Clamp01(since / FoamLife))));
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
                float a = (i == 0 ? 0.55f : 0.42f - i * 0.03f) * Mathf.Clamp01(age / 0.08f) * (1f - Mathf.Clamp01(age / RippleLife));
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
                var turn = cam.transform.rotation * RockTurn(BreakAt);
                var sits = turn * SpaceRock.Centre(i) * scale;
                var camT = cam.transform;
                var outward = Vector3.ProjectOnPlane(sits, camT.forward).normalized;
                pieces[i].localPosition = Bottom + sits + outward * 3.6f * spread - camT.forward * 0.6f * spread + Vector3.down * 0.8f * spread;
                pieces[i].localScale = Vector3.one * scale;
                pieces[i].rotation = Quaternion.AngleAxis(PieceTurn * spread, Vector3.Cross(outward, camT.forward)) * Quaternion.AngleAxis(PieceRoll[i] * spread, camT.forward) * turn;
            }
            // The broken edges glow for a moment.
            pieceMat.SetFloat("_Crack", broken ? 1f - S(0.1f, 1.1f, since) : 0f);
            foreach (var c in chips)
            {
                c.t.gameObject.SetActive(broken);
                if (!broken) continue;
                c.t.localPosition = Bottom + cam.transform.rotation * (c.v * (0.25f + spread)) + Vector3.down * 0.35f * since * since;
                c.t.localScale = Vector3.one * c.size;
                c.t.rotation = Quaternion.Euler(c.life + since * 70f, c.life * 2f, since * 50f);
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

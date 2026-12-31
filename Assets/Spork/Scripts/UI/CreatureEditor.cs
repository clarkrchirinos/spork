using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Fish;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The creature creator: the creature stands in a little meadow with very little on the screen round it. Three modes:
    /// Build (picture tabs down the left; a part dragged out sticks to the cursor until you let go, and goes on anywhere on
    /// the body), Paint (two colours, a pattern and the kind of skin) and Try it (walk, sing, dance, pose).
    /// In Build, click and hold the body anywhere and drag that part of the spine wherever you like: the rest follows like a
    /// rope, and the feet stay on the floor (unless you lift one). Scroll there to make it thicker or thinner. Handles show only
    /// near the cursor: hip, knee and foot on a leg, shoulder, elbow and hand on an arm, dots along the spine, arrows at the ends that make the body longer or
    /// shorter, and one above the back that makes the whole creature stand higher or lower.
    /// Every change can be undone. The same screen is used by the secret species and tribe makers.
    public class CreatureEditor : MonoBehaviour
    {
        /// The stand is far off over the sea, out of sight of the island.
        public static readonly Vector3 StagePos = new Vector3(1500f, 40f, 0f);

        public static readonly Color[] Swatches =
        {
            new Color(0.45f, 0.86f, 0.74f), new Color(0.45f, 0.76f, 0.96f), new Color(0.36f, 0.5f, 0.86f), new Color(0.72f, 0.6f, 0.98f), new Color(0.62f, 0.36f, 0.66f), new Color(1f, 0.62f, 0.74f),
            new Color(0.92f, 0.36f, 0.33f), new Color(1f, 0.6f, 0.35f), new Color(1f, 0.85f, 0.42f), new Color(0.66f, 0.9f, 0.42f), new Color(0.32f, 0.6f, 0.38f), new Color(0.62f, 0.45f, 0.32f),
            new Color(0.9f, 0.95f, 0.95f), new Color(0.6f, 0.62f, 0.66f), new Color(0.26f, 0.27f, 0.34f),
        };
        static readonly (CreaturePattern pattern, string name)[] Patterns =
        {
            (CreaturePattern.Plain, "Plain"), (CreaturePattern.Spots, "Spots"), (CreaturePattern.Stripes, "Stripes"),
            (CreaturePattern.Patches, "Patches"), (CreaturePattern.Saddle, "Dark back"), (CreaturePattern.Bands, "Tail bands"),
        };

        public enum EditMode { Build, Paint, Try }
        public EditMode Mode { get; private set; }

        /// The part folders: a name on its tab, and the groups of parts inside.
        public static readonly (string name, CreaturePartGroup[] groups)[] Folders =
        {
            ("Mouths", new[] { CreaturePartGroup.Mouth }),
            ("Eyes", new[] { CreaturePartGroup.Eyes }),
            ("Legs", new[] { CreaturePartGroup.Legs, CreaturePartGroup.Feet }),
            ("Arms", new[] { CreaturePartGroup.Arms }),
            ("Attack", new[] { CreaturePartGroup.Attack }),
            ("Social", new[] { CreaturePartGroup.Social }),
            ("More", new[] { CreaturePartGroup.Wings, CreaturePartGroup.Defence, CreaturePartGroup.Decoration }),
        };

        public static int FolderOf(CreaturePartDef def)
        {
            for (int i = 0; i < Folders.Length; i++)
                if (System.Array.IndexOf(Folders[i].groups, def.group) >= 0) return i;
            return Folders.Length - 1;
        }

        public const string Help = "Drag parts onto your creature. Hold its body and drag to bend it. Drag the background to turn it.";
        public const string PaintHelp = "Pick your colours and a pattern. Drag to turn your creature.";
        public const string TryHelp = "See your creature move. Drag to turn it.";
        /// The tip for the mode you're in, when there's nothing else to say.
        string ModeHelp => Mode == EditMode.Paint ? PaintHelp : Mode == EditMode.Try ? TryHelp : Help;
        public const string NoMouth = "Your creature needs a mouth to eat. Add one before you walk.";
        public const string Locked = "You haven't found this part yet. Make friends, win fights and dig in bone piles to find parts.";
        static readonly Color HandleColor = CreatorLook.Light;

        class Held
        {
            public CreaturePartDef def;
            public float scale = 1f;
            public bool dragging;
            /// Arms that were on the creature before keep their shape.
            public CreaturePart like;
        }

        class Tile
        {
            public CreaturePartDef def;
            public GameObject go;
            public Image bg, padlock, cost;
            public Text costText;
            public RawImage pic;
        }

        /// A leg or arm handle: which pair (its right-hand one's uid) and which joint (0 hip or shoulder, 1 knee or elbow, 2 foot or hand).
        public struct LegHandle
        {
            public int uid, joint;
            public bool arm;
            public bool Valid => uid != 0;
        }

        CreatureStageGame game;
        public CreatureBody body;
        Canvas canvas;
        public CreatureDesign working;
        public int budget;
        /// The parts found so far (the rest have padlocks).
        public HashSet<string> unlocked = new HashSet<string>();
        bool open, mirror = true, orbiting;
        public float yaw = 140f, pitch = 14f, zoom = 1f;
        Held held;
        public bool Holding => held != null;
        Transform ghostA, ghostB;
        readonly List<Tile> tiles = new List<Tile>();
        readonly List<(Button button, Image ring)> folderTabs = new List<(Button, Image)>();
        /// The folder open on the left.
        public int folder;
        RectTransform partsPanel;
        readonly List<(string stat, RectTransform fill, Text value)> meters = new List<(string, RectTransform, Text)>();
        public readonly List<(Button button, BodyTexture value)> textureButtons = new List<(Button, BodyTexture)>();
        public readonly List<(Button button, FishShape value)> shapeButtons = new List<(Button, FishShape)>();
        readonly List<(CreatureKind kind, Image bg, Text label)> kindButtons = new List<(CreatureKind, Image, Text)>();
        readonly List<(Button button, EditMode mode)> modeTabs = new List<(Button, EditMode)>();
        readonly List<(Color color, Image ring)> bodySwatches = new List<(Color, Image)>(), accentSwatches = new List<(Color, Image)>();
        readonly List<(CreaturePattern pattern, Image ring, Image body, Image marks)> patternButtons = new List<(CreaturePattern, Image, Image, Image)>();
        Image autoAccent;
        Text dnaText, infoText, dietText, legsText, newHint, mirrorLabel, folderTitle, cardName, cardCost, cardText;
        Button walkBtn, undoBtn, redoBtn;
        RectTransform buildUi, paintUi, tryUi, statsCard, shapeBox, hoverCard;
        InputField nameField;
        Button doneBtn;
        RectTransform dnaBox, kindBox;
        float warnUntil;
        Transform stage;
        Material handleMat;

        // The spine: a dot on each section (shown when the cursor is near), an arrow at each end.
        readonly List<Transform> dots = new List<Transform>();
        Transform headArrow, tailArrow, heightArrow;
        /// What's being dragged on the spine: -1 nothing, 0..n-1 a section's dot (bends it), 100 the head arrow, 101 the tail arrow.
        /// (102 is the arrow above the back: it drags the whole body up or down.)
        int dragHandle = -1;
        float dragStretch;
        Vector2 lastMouse;
        /// How close (on the screen) the cursor has to be for a spine dot to show.
        public const float DotShowPixels = 90f, LegShowPixels = 100f, ArrowShowPixels = 170f;
        /// Where the dragged section should be (x up, y forward, in the torso's space): the cursor's own movement added up, so
        /// the spine catches up with it again after being stopped by the floor.
        Vector2 dragTo;

        // The leg and arm handles: three per pair, on the one facing the camera.
        readonly List<(Transform t, LegHandle h)> legHandles = new List<(Transform, LegHandle)>();
        LegHandle dragLeg;
        /// Dragging in the world: a flat plane facing the camera, and where the cursor last met it.
        Plane dragPlane;
        Vector3 dragLast;
        /// Dragging the body up or down (how high it stands).
        public bool DraggingBody { get; private set; }

        /// "Test walk": the creature walks on the spot so you can see the legs move.
        public bool testWalk;

        // The secret species and tribe makers.
        SpeciesEntry entry;
        System.Action<SpeciesEntry> makerDone;
        /// Why it can't be handed back yet, in words for the designer (null: it can).
        System.Func<CreatureDesign, string> notYet;
        public bool MakerMode => makerDone != null;

        public bool NewCreature { get; private set; }
        /// The last visit, before the first fire: the button lights it.
        public bool LastTime { get; private set; }
        public Button DoneButton => doneBtn;
        public Text TopLine => newHint;
        const string GrownLegs = "Your fish has grown legs! Change it as you like, then press Walk!";
        public const string LastLine = "One last change. Your whole tribe will look like this.", LightText = "Light the fire!";
        public bool IsOpen => open;
        public Canvas Canvas => canvas;

        public void Init(CreatureStageGame g)
        {
            game = g;
            stage = new GameObject("Creature editor stage").transform;
            stage.position = StagePos;

            var skin = game.skinMaterial != null ? game.skinMaterial : new Material(Shader.Find("Spork/CreatureSkin"));
            CreatorMeadow.Build(stage, skin);
            // Handles are plain bright shapes, the same from every side.
            handleMat = new Material(skin) { name = "handles" };
            handleMat.SetFloat("_Unlit", 1f);
            var go = new GameObject("Editor creature");
            go.transform.SetParent(stage, false);
            body = go.AddComponent<CreatureBody>();

            headArrow = Handle(stage, "head arrow", true);
            tailArrow = Handle(stage, "tail arrow", true);
            heightArrow = Handle(stage, "height arrow", true);
            stage.gameObject.SetActive(false);

            canvas = UiKit.MakeCanvas(gameObject, 20);
            BuildUi(canvas.transform);
            canvas.enabled = false;
        }

        static Mesh ArrowMesh => Sculpt.Cached("creatorArrow", s =>
            s.Tube(new[] { new Vector3(0f, 0f, -0.14f), new Vector3(0f, 0f, 0.02f), new Vector3(0f, 0f, 0.03f), new Vector3(0f, 0f, 0.22f) }, new[] { 0.045f, 0.045f, 0.12f, 0.012f }, (k, o) => Sculpt.Ink.Skin(-1f), 14, 3));
        static Mesh DotMesh => Sculpt.Cached("creatorDot", s => s.Ball(Vector3.zero, 1f, Sculpt.Ink.Skin(-1f), 16, 10));

        Transform Handle(Transform parent, string name, bool arrow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = arrow ? ArrowMesh : DotMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = handleMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!arrow) go.transform.localScale = Vector3.one * 0.075f;
            return go.transform;
        }

        // ---------- UI ----------

        static readonly Vector2 TopLeft = new Vector2(0f, 1f), TopRight = Vector2.one, BottomMid = new Vector2(0.5f, 0f), TopMid = new Vector2(0.5f, 1f);

        static RectTransform At(Component c, Vector2 anchor, float x0, float y0, float x1, float y1) =>
            ((RectTransform)c.transform).Place(anchor, anchor, new Vector2(x0, y0), new Vector2(x1, y1));

        /// The buttons left of the Done button, and where they are.
        readonly List<(Button button, float x0, float x1)> beside = new List<(Button, float, float)>();

        /// The Done button is this much wider than for "Walk!", and the ones beside it make room.
        void PlaceDone(float wider)
        {
            At(doneBtn, TopRight, -156f - wider, -76f, -16f, -16f);
            foreach (var (b, x0, x1) in beside) At(b, TopRight, x0 - wider, -68f, x1 - wider, -24f);
        }

        void BuildUi(Transform root)
        {
            // Top left: the DNA (or, in the species maker, the kind of creature).
            dnaBox = At(CreatorLook.Card(root, "DNA"), TopLeft, 16f, -72f, 196f, -16f);
            dnaText = UiKit.Label(dnaBox, "0", 32, CreatorLook.Coral, TextAnchor.MiddleLeft, FontStyle.Bold);
            dnaText.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(20f, 0f), new Vector2(-64f, 0f));
            UiKit.Label(dnaBox, "DNA", 18, CreatorLook.Muted, TextAnchor.MiddleRight, FontStyle.Bold).rectTransform
                .Place(Vector2.zero, Vector2.one, new Vector2(20f, 0f), new Vector2(-18f, 0f));
            kindBox = At(CreatorLook.Card(root, "Kind"), TopLeft, 16f, -72f, 386f, -16f);
            var kinds = new[] { CreatureKind.Shy, CreatureKind.Calm, CreatureKind.Fierce, CreatureKind.Giant };
            for (int i = 0; i < kinds.Length; i++)
            {
                var k = kinds[i];
                var b = CreatorLook.Btn(kindBox, k.ToString(), k.ToString(), 16, () => { if (entry != null) entry.kind = k; Refresh(); });
                b.GetComponent<RectTransform>().Place(new Vector2(i / 4f, 0f), new Vector2((i + 1) / 4f, 1f), new Vector2(i == 0 ? 8f : 3f, 8f), new Vector2(i == 3 ? -8f : -3f, -8f));
                kindButtons.Add((k, b.GetComponent<Image>(), b.GetComponentInChildren<Text>()));
            }
            kindBox.gameObject.SetActive(false);

            // Top middle: the three modes.
            var modes = At(CreatorLook.Card(root, "Modes"), TopMid, -210f, -72f, 210f, -16f);
            var modeNames = new[] { "Build", "Paint", "Try it" };
            for (int i = 0; i < 3; i++)
            {
                var m = (EditMode)i;
                var b = CreatorLook.Btn(modes, modeNames[i], modeNames[i], 20, () => SetMode(m));
                b.GetComponent<RectTransform>().Place(new Vector2(i / 3f, 0f), new Vector2((i + 1) / 3f, 1f), new Vector2(i == 0 ? 7f : 3f, 7f), new Vector2(i == 2 ? -7f : -3f, -7f));
                modeTabs.Add((b, m));
            }
            newHint = UiKit.Label(root, GrownLegs, 20, CreatorLook.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            At(newHint, TopMid, -360f, -112f, 360f, -80f);
            newHint.gameObject.SetActive(false);

            // Top right: undo, redo, mirror and the way out.
            doneBtn = UiKit.Btn(root, "Done", "Walk!", 26, CreatorLook.Coral, CreatorLook.OnCoral, Close);
            CreatorLook.Lift(doneBtn.gameObject);
            Button Small(string name, string label, float x0, float x1, UnityEngine.Events.UnityAction a)
            {
                var b = UiKit.Btn(root, name, label, 17, CreatorLook.Panel, CreatorLook.Ink, a);
                beside.Add((b, x0, x1));
                CreatorLook.Lift(b.gameObject);
                return b;
            }
            mirrorLabel = Small("Mirror", "Mirror on", -274f, -168f, () => { mirror = !mirror; Refresh(); }).GetComponentInChildren<Text>();
            redoBtn = Small("Redo", "Redo", -354f, -282f, () => Redo());
            undoBtn = Small("Undo", "Undo", -432f, -360f, () => Undo());
            PlaceDone(0f);

            // Bottom middle: the creature's name, and one line of help.
            var nameBox = At(CreatorLook.Card(root, "Name"), BottomMid, -190f, 66f, 190f, 118f);
            var nameBg = UiKit.Box(nameBox, "input", CreatorLook.Tile, UiKit.Round);
            nameBg.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(6f, 6f), new Vector2(-56f, -6f));
            var nameText = UiKit.Label(nameBg.transform, "", 25, CreatorLook.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            nameText.supportRichText = false;
            nameText.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(14f, 0f), new Vector2(-14f, 0f));
            nameField = nameBg.gameObject.AddComponent<InputField>();
            nameField.textComponent = nameText;
            nameField.characterLimit = 24;
            nameField.targetGraphic = nameBg;
            nameField.customCaretColor = true;
            nameField.caretColor = CreatorLook.Coral;
            nameField.onValueChanged.AddListener(v => { if (working != null) working.name = v; });
            var dice = UiKit.Btn(nameBox, "Random name", "", 12, CreatorLook.Light, CreatorLook.Ink, RollName);
            var die = At(dice, new Vector2(1f, 0.5f), -47f, -20f, -7f, 20f);
            foreach (var (px, py) in new[] { (0.28f, 0.28f), (0.72f, 0.28f), (0.5f, 0.5f), (0.28f, 0.72f), (0.72f, 0.72f) })
            {
                var pip = UiKit.Box(die, "pip", CreatorLook.Ink, UiKit.Circle);
                pip.raycastTarget = false;
                At(pip, new Vector2(px, py), -4f, -4f, 4f, 4f);
            }
            var info = CreatorLook.Card(root, "Tip");
            At(info, BottomMid, -390f, 12f, 390f, 58f);
            info.GetComponent<Image>().raycastTarget = false;
            infoText = UiKit.Label(info, Help, 16, CreatorLook.Ink, TextAnchor.MiddleCenter);
            infoText.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(14f, 2f), new Vector2(-14f, -2f));

            // Right: what the creature can do.
            statsCard = At(CreatorLook.Card(root, "Creature"), new Vector2(1f, 0.5f), -236f, -160f, -16f, 200f);
            dietText = UiKit.Label(statsCard, "", 16, CreatorLook.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            dietText.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(16f, -34f), new Vector2(-12f, -12f));
            legsText = UiKit.Label(statsCard, "", 14, CreatorLook.Muted, TextAnchor.UpperLeft, FontStyle.Bold);
            legsText.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(16f, -72f), new Vector2(-12f, -36f));
            float y = -80f;
            foreach (var stat in new[] { "Speed", "Jump", "Bite", "Sing", "Dance", "Pose", "Glide" })
            {
                var r = UiKit.Rect(stat, statsCard).Place(new Vector2(0f, 1f), Vector2.one, new Vector2(16f, y - 24f), new Vector2(-14f, y));
                y -= 28f;
                UiKit.Label(r, stat, 15, CreatorLook.Muted);
                var val = UiKit.Label(r, "", 14, CreatorLook.Ink, TextAnchor.MiddleRight, FontStyle.Bold);
                var well = UiKit.Box(r, "meter", CreatorLook.Tile, UiKit.Round);
                well.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(54f, -6f), new Vector2(-34f, 6f));
                var fill = UiKit.Box(well.transform, "fill", CreatorLook.Leaf, UiKit.Round);
                foreach (var g in new[] { well, fill }) { g.raycastTarget = false; g.pixelsPerUnitMultiplier = 3f; }
                meters.Add((stat, fill.rectTransform, val));
            }
            shapeBox = UiKit.Rect("Shapes", statsCard).Place(new Vector2(0f, 1f), Vector2.one, new Vector2(12f, y - 70f), new Vector2(-12f, y - 4f));
            UiKit.Label(shapeBox, "Start from a shape", 14, CreatorLook.Muted, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform.Fill(3f);
            FishShape[] shapes = { FishShape.Normal, FishShape.Eel, FishShape.Round, FishShape.Flat };
            string[] shapeNames = { "Egg", "Long", "Round", "Tall" };
            for (int i = 0; i < 4; i++)
            {
                var v = shapes[i];
                var b = CreatorLook.Btn(shapeBox, shapeNames[i], shapeNames[i], 13, () => SetShape(v));
                b.GetComponent<RectTransform>().Place(new Vector2(i * 0.25f, 0f), new Vector2((i + 1) * 0.25f, 0f), new Vector2(2f, 2f), new Vector2(-2f, 40f));
                shapeButtons.Add((b, v));
            }

            // Build: picture tabs down the side, and the open folder's parts next to them.
            buildUi = UiKit.Rect("Build", root).Fill();
            string[] faces = { "snout_land", "eye_blue", "leg", "arms", "horn", "plume", "wings_small" };
            for (int i = 0; i < Folders.Length; i++)
            {
                int f = i;
                float y0 = -92f - i * 76f;
                var ring = UiKit.Box(buildUi, "tab " + Folders[i].name, CreatorLook.Panel, UiKit.Circle);
                ring.type = Image.Type.Simple;
                At(ring, TopLeft, 16f, y0 - 68f, 84f, y0);
                CreatorLook.Lift(ring.gameObject);
                var b = UiKit.Btn(ring.transform, Folders[i].name, "", 12, CreatorLook.Tile, CreatorLook.Ink, () => OpenFolder(f), UiKit.Circle);
                b.GetComponent<Image>().type = Image.Type.Simple;
                b.GetComponent<RectTransform>().Fill(5f);
                var tex = game != null ? game.Icon(faces[i]) : null;
                if (tex != null)
                {
                    var pic = UiKit.Rect("image", b.transform).Fill(6f).gameObject.AddComponent<RawImage>();
                    pic.texture = tex;
                    pic.raycastTarget = false;
                }
                folderTabs.Add((b, ring));
            }
            partsPanel = CreatorLook.Card(buildUi, "Parts");
            folderTitle = UiKit.Label(partsPanel, "", 19, CreatorLook.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            folderTitle.rectTransform.Place(new Vector2(0f, 1f), Vector2.one, new Vector2(16f, -TilesTop), new Vector2(-12f, 0f));
            foreach (var def in CreaturePartCatalog.All) tiles.Add(MakeTile(partsPanel, def));
            hoverCard = CreatorLook.Card(buildUi, "Part card");
            hoverCard.GetComponent<Image>().raycastTarget = false;
            cardName = UiKit.Label(hoverCard, "", 19, CreatorLook.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            cardName.rectTransform.Fill(14f);
            cardCost = UiKit.Label(hoverCard, "", 16, CreatorLook.Coral, TextAnchor.UpperRight, FontStyle.Bold);
            cardCost.rectTransform.Fill(14f);
            cardText = UiKit.Label(hoverCard, "", 15, CreatorLook.Muted, TextAnchor.UpperLeft);
            cardText.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(14f, 10f), new Vector2(-14f, -42f));
            hoverCard.gameObject.SetActive(false);

            BuildPaint(root);

            // Try it: what the creature can do on the spot.
            tryUi = At(CreatorLook.Card(root, "Try"), BottomMid, -250f, 128f, 250f, 192f);
            string[] acts = { "Walk", "Sing", "Dance", "Pose" };
            for (int i = 0; i < 4; i++)
            {
                int m = i;
                var b = CreatorLook.Btn(tryUi, acts[i], acts[i], 20, () => Try(m));
                b.GetComponent<RectTransform>().Place(new Vector2(i * 0.25f, 0f), new Vector2((i + 1) * 0.25f, 1f), new Vector2(i == 0 ? 8f : 4f, 8f), new Vector2(i == 3 ? -8f : -4f, -8f));
                if (i == 0) walkBtn = b;
            }
            SetMode(EditMode.Build);
        }

        void BuildPaint(Transform root)
        {
            paintUi = At(CreatorLook.Card(root, "Paint"), TopLeft, 16f, -778f, 316f, -92f);
            float y = -14f;
            RectTransform Row(float h, float gap = 8f)
            {
                var r = UiKit.Rect("row", paintUi).Place(new Vector2(0f, 1f), Vector2.one, new Vector2(16f, y - h), new Vector2(-16f, y));
                y -= h + gap;
                return r;
            }
            void Title(string t) => UiKit.Label(Row(24f, 4f), t, 17, CreatorLook.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            Image Dot(RectTransform r, int i, Color c, UnityEngine.Events.UnityAction a, out Image face)
            {
                const float step = 44.5f;
                var ring = UiKit.Box(r, "swatch", Color.clear, UiKit.Circle);
                ring.type = Image.Type.Simple;
                ring.raycastTarget = false;
                At(ring, TopLeft, (i % 6) * step, -(i / 6) * 48f - 45f, (i % 6) * step + 45f, -(i / 6) * 48f);
                var b = UiKit.Btn(ring.transform, "colour", "", 10, c, Color.clear, a, UiKit.Circle);
                face = b.GetComponent<Image>();
                face.type = Image.Type.Simple;
                b.GetComponent<RectTransform>().Fill(5f);
                return ring;
            }
            Title("Body colour");
            var body = Row(141f, 10f);
            for (int i = 0; i < Swatches.Length; i++) { var c = Swatches[i]; bodySwatches.Add((c, Dot(body, i, c, () => SetColor(c), out _))); }
            Title("Second colour");
            var second = Row(141f, 10f);
            accentSwatches.Add((new Color(0f, 0f, 0f, 0f), Dot(second, 0, Color.white, () => SetAccent(new Color(0f, 0f, 0f, 0f)), out autoAccent)));
            UiKit.Label(autoAccent.transform, "Auto", 12, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            for (int i = 0; i < Swatches.Length; i++) { var c = Swatches[i]; accentSwatches.Add((c, Dot(second, i + 1, c, () => SetAccent(c), out _))); }
            Title("Pattern");
            var pats = Row(186f, 10f);
            for (int i = 0; i < Patterns.Length; i++)
            {
                var (p, name) = Patterns[i];
                float x0 = (i % 3) * 91f, y0 = -(i / 3) * 94f;
                var ring = UiKit.Box(pats, name, Color.clear, UiKit.Circle);
                ring.type = Image.Type.Simple;
                ring.raycastTarget = false;
                At(ring, TopLeft, x0 + 8f, y0 - 70f, x0 + 78f, y0);
                var b = UiKit.Btn(ring.transform, "face", "", 10, Color.white, Color.clear, () => SetPattern(p), UiKit.Circle);
                var face = b.GetComponent<Image>();
                face.type = Image.Type.Simple;
                b.GetComponent<RectTransform>().Fill(5f);
                var marks = UiKit.Box(b.transform, "marks", Color.white, CreatorLook.PatternSprite(p));
                marks.type = Image.Type.Simple;
                marks.raycastTarget = false;
                marks.rectTransform.Fill();
                At(UiKit.Label(pats, name, 14, CreatorLook.Muted, TextAnchor.MiddleCenter, FontStyle.Bold), TopLeft, x0, y0 - 90f, x0 + 86f, y0 - 70f);
                patternButtons.Add((p, ring, face, marks));
            }
            Title("Skin");
            var skins = Row(40f);
            string[] names = { "Shiny", "Soft", "Chunky", "Blocky" };
            BodyTexture[] values = { BodyTexture.Smooth, BodyTexture.Normal, BodyTexture.Polygon, BodyTexture.MorePolygon };
            for (int i = 0; i < 4; i++)
            {
                var v = values[i];
                var b = CreatorLook.Btn(skins, names[i], names[i], 14, () => SetTexture(v));
                b.GetComponent<RectTransform>().Place(new Vector2(i * 0.25f, 0f), new Vector2((i + 1) * 0.25f, 1f), new Vector2(2f, 0f), new Vector2(-2f, 0f));
                textureButtons.Add((b, v));
            }
        }

        public const float TileW = 88f, TileH = 88f, TileGap = 6f;
        const float PanelTop = 92f, PanelX = 96f, PanelPad = 11f;
        /// Where the tiles start under the folder's name.
        const float TilesTop = 44f;
        /// How many parts a folder can show: 3 across, 7 down.
        public const int FolderRoom = 21;

        Tile MakeTile(RectTransform parent, CreaturePartDef def)
        {
            var bg = UiKit.Box(parent, def.name, CreatorLook.Tile, UiKit.Round);
            var rt = bg.rectTransform;
            var t = new Tile { def = def, go = bg.gameObject, bg = bg };
            var tex = game != null ? game.Icon(def.id) : null;
            if (tex != null)
            {
                t.pic = UiKit.Rect("image", rt).Fill(6f).gameObject.AddComponent<RawImage>();
                t.pic.texture = tex;
                t.pic.raycastTarget = false;
            }
            else
                At(UiKit.Box(rt, "dot", def.color, UiKit.Circle), new Vector2(0.5f, 0.5f), -20f, -20f, 20f, 20f);
            t.cost = UiKit.Box(rt, "cost", CreatorLook.Panel, UiKit.Circle);
            t.cost.type = Image.Type.Simple;
            t.cost.raycastTarget = false;
            At(t.cost, new Vector2(1f, 0f), -28f, 3f, -3f, 28f);
            t.costText = UiKit.Label(t.cost.transform, def.cost.ToString(), 13, CreatorLook.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.padlock = UiKit.Box(rt, "Padlock", CreatorLook.Light, FishHud.PadlockSprite());
            t.padlock.type = Image.Type.Simple;
            t.padlock.raycastTarget = false;
            At(t.padlock, new Vector2(1f, 0f), -29f, 4f, -4f, 32f);

            var trigger = bg.gameObject.AddComponent<EventTrigger>();
            AddTrigger(trigger, EventTriggerType.PointerDown, () => Pick(def, true));
            AddTrigger(trigger, EventTriggerType.PointerEnter, () => ShowCard(t));
            AddTrigger(trigger, EventTriggerType.PointerExit, () => HideCard(t));
            return t;
        }

        Tile pointed;

        /// The little card about a part, next to the parts while you point at one.
        void ShowCard(Tile t)
        {
            if (held != null) return;
            pointed = t;
            bool have = Unlocked(t.def);
            cardName.text = t.def.name;
            cardCost.text = MakerMode || t.def.cost == 0 ? "" : t.def.cost + " DNA";
            cardText.text = have ? t.def.description : Locked;
            float w = 290f, h = 46f + Mathf.Ceil(cardText.text.Length / 36f) * 19f + 12f;
            float x = PanelX + partsPanel.rect.width + 10f, y = -PanelTop + t.bg.rectTransform.offsetMax.y;
            At(hoverCard, TopLeft, x, y - h, x + w, y);
            hoverCard.gameObject.SetActive(true);
            Refresh();
        }

        /// Points at a part in the open folder as the mouse would (null: at none), for the checks and pictures.
        public void PointAt(string id)
        {
            var t = tiles.Find(x => x.def.id == id);
            if (t != null) ShowCard(t);
            else HideCard(pointed);
        }

        void HideCard(Tile t)
        {
            if (pointed != t || t == null) return;
            pointed = null;
            hoverCard.gameObject.SetActive(false);
            Refresh();
        }

        /// Opens a folder of parts on the left (the others' parts are hidden).
        public void OpenFolder(int f)
        {
            folder = Mathf.Clamp(f, 0, Folders.Length - 1);
            pointed = null;
            hoverCard.gameObject.SetActive(false);
            folderTitle.text = Folders[folder].name;
            int n = 0;
            foreach (var t in tiles)
            {
                bool show = FolderOf(t.def) == folder && (!t.def.devOnly || MakerMode) && n < FolderRoom;
                t.go.SetActive(show);
                if (!show) continue;
                float x0 = PanelPad + (n % 3) * (TileW + TileGap), y0 = -TilesTop - (n / 3) * (TileH + TileGap);
                At(t.bg, TopLeft, x0, y0 - TileH, x0 + TileW, y0);
                n++;
            }
            // The panel is only as big as its parts need.
            int rows = Mathf.Max(1, Mathf.CeilToInt(n / 3f));
            At(partsPanel, TopLeft, PanelX, -PanelTop - (TilesTop + rows * (TileH + TileGap) - TileGap + PanelPad), PanelX + PanelPad * 2f + 3f * TileW + 2f * TileGap, -PanelTop);
            for (int i = 0; i < folderTabs.Count; i++) folderTabs[i].ring.color = i == folder ? CreatorLook.Coral : CreatorLook.Panel;
        }

        // ---------- Modes ----------

        public void SetMode(EditMode m)
        {
            Mode = m;
            DropHeld();
            Point(null);
            if (m != EditMode.Try) { testWalk = false; if (body != null) body.move = 0; }
            buildUi.gameObject.SetActive(m == EditMode.Build);
            paintUi.gameObject.SetActive(m == EditMode.Paint);
            tryUi.gameObject.SetActive(m == EditMode.Try);
            statsCard.gameObject.SetActive(m != EditMode.Paint);
            shapeBox.gameObject.SetActive(m == EditMode.Build);
            At(statsCard, new Vector2(1f, 0.5f), -236f, m == EditMode.Build ? -160f : -86f, -16f, 200f);
            foreach (var (b, mode) in modeTabs) CreatorLook.Lit(b, mode == m);
            infoText.text = ModeHelp;
            if (!open) return;
            PlaceCamera();
            Refresh();
        }

        /// Try it: 0 walks on the spot (press again to stop), 1 sings, 2 dances, 3 poses.
        public void Try(int act)
        {
            if (act == 0) { testWalk = !testWalk; body.move = 0; }
            else { testWalk = false; body.move = act; body.moveTime = 0f; }
            Refresh();
        }

        /// How long singing, dancing or posing goes on.
        public const float TryTime = 2.6f;

        // ---------- Undo ----------

        struct Snapshot { public string design; public int dna; }
        readonly List<Snapshot> undo = new List<Snapshot>(), redo = new List<Snapshot>();
        Snapshot now;
        bool changed;
        float changedAt;
        public const int MostUndo = 80;
        public bool CanUndo => changed || undo.Count > 0;
        public bool CanRedo => redo.Count > 0;

        Snapshot Take()
        {
            // The name isn't part of it: undoing a leg shouldn't rename the creature.
            string name = working.name;
            working.name = "";
            var s = new Snapshot { design = JsonUtility.ToJson(working), dna = budget };
            working.name = name;
            return s;
        }

        /// Notes the change just made as one step that can be undone.
        void Record()
        {
            changed = false;
            var s = Take();
            if (s.design == now.design) { now = s; return; }
            undo.Add(now);
            if (undo.Count > MostUndo) undo.RemoveAt(0);
            redo.Clear();
            now = s;
        }

        public bool Undo() => Step(undo, redo);
        public bool Redo() => Step(redo, undo);

        bool Step(List<Snapshot> from, List<Snapshot> to)
        {
            DropHeld();
            if (changed) Record();
            if (from.Count == 0) return false;
            to.Add(now);
            now = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            string name = working.name;
            working = JsonUtility.FromJson<CreatureDesign>(now.design);
            working.name = name;
            budget = now.dna;
            Rebuild();
            changed = false;
            PlaceCamera();
            Refresh();
            return true;
        }

        void Changed()
        {
            changed = true;
            changedAt = Time.unscaledTime;
        }

        /// The parts shown in the open folder (for the checks).
        public List<string> ShownParts()
        {
            var list = new List<string>();
            foreach (var t in tiles) if (t.go.activeSelf) list.Add(t.def.id);
            return list;
        }

        /// How far down the room for a full folder (FolderRoom tiles) reaches, and the panel's height on a 16:9 screen,
        /// in the screen layout's units (for the checks: nothing runs off the bottom).
        public (float roomBottom, float panelHeight) FolderFit()
        {
            int rows = Mathf.CeilToInt(FolderRoom / 3f);
            float bottom = TilesTop + rows * (TileH + TileGap) - TileGap + PanelPad;
            float screen = canvas.GetComponent<CanvasScaler>().referenceResolution.y;
            return (bottom, screen - PanelTop - 16f);
        }

        static void AddTrigger(EventTrigger trigger, EventTriggerType type, System.Action action)
        {
            var e = new EventTrigger.Entry { eventID = type };
            e.callback.AddListener(_ => action());
            trigger.triggers.Add(e);
        }

        // ---------- Open / close ----------

        float savedFogStart, savedFogEnd;

        /// Opens the editor on the player's creature. newCreature: the first time, straight after the fish stage.
        public void Open(CreatureDesign design, int dna, IEnumerable<string> found, bool newCreature = false, bool lastTime = false)
        {
            working = design.Clone();
            budget = dna;
            unlocked = new HashSet<string>(found);
            held = null;
            dragHandle = -1;
            dragLeg = default;
            DraggingBody = false;
            testWalk = false;
            yaw = 140f; pitch = 14f; zoom = 1f;
            NewCreature = newCreature;
            LastTime = lastTime;
            open = true;
            stage.gameObject.SetActive(true);
            body.move = 0;
            body.bounce = 0f;
            Rebuild();
            undo.Clear();
            redo.Clear();
            changed = false;
            now = Take();
            nameField.gameObject.SetActive(true);
            nameField.SetTextWithoutNotify(working.name);
            newHint.gameObject.SetActive(newCreature || lastTime);
            newHint.text = lastTime ? LastLine : GrownLegs;
            doneBtn.GetComponentInChildren<Text>().text = MakerMode ? "Done" : lastTime ? LightText : "Walk!";
            PlaceDone(lastTime ? 50f : 0f);
            dnaBox.gameObject.SetActive(!MakerMode);
            kindBox.gameObject.SetActive(MakerMode);
            canvas.enabled = true;
            savedFogStart = RenderSettings.fogStartDistance;
            savedFogEnd = RenderSettings.fogEndDistance;
            RenderSettings.fogStartDistance = 400f;
            RenderSettings.fogEndDistance = 900f;
            OpenFolder(folder);
            SetMode(EditMode.Build);
        }

        /// Opens the editor on one of the wild species (every part, no DNA). Done hands the edited species back.
        public void OpenForMaker(SpeciesEntry e, System.Action<SpeciesEntry> done)
        {
            entry = e.Clone();
            makerDone = done;
            notYet = null;
            var all = new List<string>();
            foreach (var p in CreaturePartCatalog.All) all.Add(p.id);
            Open(entry.design, 99999, all);
        }

        /// The same for a tribe's or a civilization's creature: there is no kind to pick. With notYet, Done only works once it
        /// has no complaint.
        public void OpenForTribe(CreatureDesign d, System.Action<CreatureDesign> done, System.Func<CreatureDesign, string> notYet = null)
        {
            OpenForMaker(new SpeciesEntry { design = d }, e => done(e.design));
            this.notYet = notYet;
            kindBox.gameObject.SetActive(false);
        }

        public void Close()
        {
            string trouble = MakerMode ? notYet?.Invoke(working) : CreatureStats.From(working).diet == Diet.None ? NoMouth : null;
            if (trouble != null)
            {
                DropHeld();
                warnUntil = Time.unscaledTime + 4f;
                infoText.text = trouble;
                infoText.color = CreatorLook.Warn;
                return;
            }
            warnUntil = 0f;
            DropHeld();
            open = false;
            nameField.DeactivateInputField();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            nameField.gameObject.SetActive(false);
            canvas.enabled = false;
            stage.gameObject.SetActive(false);
            RenderSettings.fogStartDistance = savedFogStart;
            RenderSettings.fogEndDistance = savedFogEnd;
            if (string.IsNullOrWhiteSpace(working.name)) working.name = new CreatureDesign().name;
            if (MakerMode)
            {
                entry.design = working.Clone();
                var done = makerDone;
                makerDone = null;
                var e = entry;
                entry = null;
                done(e);
                return;
            }
            game.CloseEditor(working.Clone(), budget);
        }

        public const float ViewDistance = 4.4f, MinZoom = 0.55f, MaxZoom = 1.8f;

        /// The camera circles the stand, far enough back to see the whole creature, looking at its middle.
        public void PlaceCamera()
        {
            var cam = game.cam != null ? game.cam.Cam : null;
            if (cam == null || body.Skin == null) return;
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            float size = Mathf.Max(1f, body.Length / 2.2f, body.Height / 1.4f);
            float dist = ViewDistance * zoom * size;
            // In the middle of the room left between the panels.
            float aside = Mode == EditMode.Try ? 0f : Mode == EditMode.Paint ? 0.16f : 0.08f;
            var look = StagePos + Vector3.up * body.Height * 0.45f - rot * Vector3.right * dist * aside;
            cam.transform.SetPositionAndRotation(look - rot * Vector3.forward * dist, rot);
            if (working != null) PlaceHandles(-1, default, null);
        }

        // ---------- Changing the creature ----------

        void Rebuild()
        {
            lit = null;
            body.Build(working);
            RebuildHandles();
            Changed();
            Refresh();
        }

        public void RollName()
        {
            if (working == null) return;
            string name;
            int tries = 0;
            do name = CellEditor.RandomName(); while ((name == working.name || CellEditor.VowelCount(name) < 2) && ++tries < 20);
            working.name = name;
            nameField.SetTextWithoutNotify(name);
        }

        public string ShownName => nameField.text;

        public void SetColor(Color c)
        {
            working.bodyColor = new Color(c.r, c.g, c.b, 1f);
            Recolour();
        }

        /// The second colour (see-through: picked to go with the body colour).
        public void SetAccent(Color c)
        {
            working.accentColor = c;
            Recolour();
        }

        public void SetPattern(CreaturePattern p)
        {
            working.pattern = p;
            Recolour();
        }

        void Recolour()
        {
            body.ApplyColor();
            Changed();
            Refresh();
        }

        public void SetTexture(BodyTexture t)
        {
            working.bodyTexture = t;
            Rebuild();
        }

        public void SetShape(FishShape s)
        {
            working.SetShape(s);
            Rebuild();
            PlaceCamera();
        }

        public bool Unlocked(CreaturePartDef def) => MakerMode || unlocked.Contains(def.id);
        int Cost(CreaturePartDef def) => MakerMode || def == null ? 0 : def.cost;

        public void Pick(CreaturePartDef def, bool dragging)
        {
            if (!Unlocked(def))
            {
                infoText.text = def.name + ": " + Locked;
                return;
            }
            if (Cost(def) > budget)
            {
                infoText.text = "Not enough DNA for " + def.name + ". It costs " + def.cost + ". Eat food to earn DNA.";
                return;
            }
            DropHeld();
            hoverCard.gameObject.SetActive(false);
            Point(null);
            held = new Held { def = def, dragging = dragging };
            ghostA = Ghost(def, false);
            ghostB = def.group == CreaturePartGroup.Feet || def.group == CreaturePartGroup.Legs ? null : Ghost(def, true);
            infoText.text = def.group == CreaturePartGroup.Feet
                ? "Drag the " + def.name.ToLower() + " onto a leg and let go to put it on both legs of that pair."
                : def.group == CreaturePartGroup.Legs
                    ? "Drag the leg onto your creature. Its twin goes on the other side."
                    : "Drag the " + def.name.ToLower() + " anywhere on your creature and let go to put it there. Let go anywhere else to put it back.";
        }

        /// The part being dragged: it hangs on the cursor, and snaps onto the body when over it.
        Transform Ghost(CreaturePartDef def, bool mirrored)
        {
            var skin = CreatureSkins.Of(working);
            GameObject go;
            if (def.group == CreaturePartGroup.Feet) go = CreaturePartFactory.Foot(def.id, stage, skin, 1.3f * body.PartSize);
            else if (def.group == CreaturePartGroup.Legs) go = CreaturePartFactory.LegModel(stage, skin);
            else
            {
                go = CreaturePartFactory.Build(def, stage, mirrored, skin);
                go.transform.localScale = Vector3.one * body.PartSize;
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return go.transform;
        }

        void DropHeld()
        {
            held = null;
            if (ghostA != null) CellAssets.Kill(ghostA.gameObject);
            if (ghostB != null) CellAssets.Kill(ghostB.gameObject);
            ghostA = ghostB = null;
        }

        /// Where legs can go round the body: anywhere but along the very top of the back.
        public const float LegHighest = 30f, LegLowest = 175f;
        /// A part this close to the middle line (top or belly) sits on it alone, with no mirror twin.
        public const float MiddleSnap = 16f;

        /// Where a part dropped at a spot goes: right there, anywhere on the skin (legs keep off the top of the back).
        public static (float along, float around) Settle(CreaturePartDef def, float along, float around)
        {
            along = Mathf.Clamp01(along);
            float side = Mathf.DeltaAngle(0f, around) < 0f ? -1f : 1f;
            float up = Mathf.Abs(Mathf.DeltaAngle(0f, around));
            if (def.group == CreaturePartGroup.Legs) return (Mathf.Clamp(along, 0.05f, 0.95f), side * Mathf.Clamp(up, LegHighest, LegLowest));
            if (up < MiddleSnap) return (along, 0f);
            if (up > 180f - MiddleSnap) return (along, 180f);
            return (along, side * up);
        }

        static bool OnMiddle(float around) => Mathf.Abs(Mathf.DeltaAngle(0f, around)) < 0.5f || Mathf.Abs(Mathf.DeltaAngle(180f, around)) < 0.5f;

        public void LetGo(bool onBody, float along, float around, CreatureLeg onLeg)
        {
            if (held == null) return;
            var h = held;
            DropHeld();
            if (h.def.group == CreaturePartGroup.Feet)
            {
                if (onLeg != null && !PutFoot(onLeg.uid, h.def.id)) infoText.text = "Not enough DNA for that.";
                return;
            }
            if (!onBody) return;
            bool ok = h.def.group == CreaturePartGroup.Legs ? AddLegs(along, around) : PlacePart(h.def, along, around, h.scale, h.like);
            if (!ok && infoText.text == Help) infoText.text = "Not enough DNA for that.";
        }

        /// Puts a part on (its mirror twin too, when Mirror is on and it's off the middle line). A new mouth replaces the old one.
        /// like: arms take on the shape of this one.
        public bool PlacePart(CreaturePartDef def, float along, float around, float scale = 1f, CreaturePart like = null)
        {
            if (!Unlocked(def)) return false;
            (along, around) = Settle(def, along, around);
            bool twin = mirror && !OnMiddle(around);
            int cost = Cost(def), refund = 0;
            var replaced = new List<CreaturePart>();
            if (def.group == CreaturePartGroup.Mouth)
                foreach (var p in working.parts)
                {
                    var d = CreaturePartCatalog.Get(p.id);
                    if (d != null && d.group == CreaturePartGroup.Mouth) { replaced.Add(p); if (p.pairUid == 0 || p.uid < p.pairUid) refund += Cost(d); }
                }
            if (cost > budget + refund) return false;
            warnUntil = 0f;
            infoText.text = Help;
            foreach (var p in replaced) working.parts.Remove(p);
            budget += refund - cost;
            var put = twin ? working.AddPair(def.id, along, around, scale) : working.Add(def.id, along, around, scale);
            if (like != null)
            {
                put.ShapeLike(like);
                working.Find(put.pairUid)?.ShapeLike(like);
            }
            body.bounce = 1f;
            Rebuild();
            return true;
        }

        /// Adds a pair of legs where the leg was dropped. Up to 4 pairs.
        public bool AddLegs(float along, float around)
        {
            var def = CreaturePartCatalog.Get("leg");
            if (working.LegPairs >= CreatureDesign.MaxLegPairs) { infoText.text = "That's the most legs a creature can have (4 pairs)."; return false; }
            if (Cost(def) > budget) return false;
            (along, around) = Settle(def, along, around);
            budget -= Cost(def);
            var leg = working.AddLegs(along, Mathf.Abs(around));
            if (leg != null)
            {
                // A new leg starts with its foot under its hip, standing on the ground.
                leg.planted = true;
                working.ShapeLeg(leg.uid, new Vector3(0.1f, -0.3f, 0.1f), new Vector3(0.14f, -0.6f, 0f));
            }
            infoText.text = Help;
            body.bounce = 1f;
            Rebuild();
            return true;
        }

        /// Gives a pair of legs a new foot (the old one's DNA comes back).
        public bool PutFoot(int legUid, string footId)
        {
            var leg = working.FindLeg(legUid);
            var def = CreaturePartCatalog.Get(footId);
            if (leg == null || def == null || !Unlocked(def)) return false;
            if (leg.footId == footId) return true;
            int refund = Cost(CreaturePartCatalog.Get(leg.footId));
            if (Cost(def) > budget + refund) return false;
            budget += refund - Cost(def);
            working.SetFoot(legUid, footId);
            body.bounce = 1f;
            Rebuild();
            return true;
        }

        public void RemovePart(CreaturePart p)
        {
            budget += Cost(CreaturePartCatalog.Get(p.id));
            working.RemovePart(p.uid);
            Rebuild();
        }

        /// Takes a pair of legs off (with their feet), giving their DNA back.
        public void RemoveLegs(CreatureLeg l)
        {
            budget += Cost(CreaturePartCatalog.Get("leg")) + Cost(CreaturePartCatalog.Get(l.footId));
            working.RemoveLegs(l.uid);
            Rebuild();
        }

        public void Resize(CreaturePart p, float by)
        {
            p.scale = Mathf.Clamp(p.scale + by, 0.5f, 1.8f);
            var twin = p.pairUid != 0 ? working.Find(p.pairUid) : null;
            if (twin != null) twin.scale = p.scale;
            Rebuild();
        }

        /// Makes a pair of legs thicker (by > 0) or thinner.
        public void Thicken(CreatureLeg l, float by)
        {
            l.thickness = Mathf.Clamp(l.thickness + by, 0.6f, 1.8f);
            var twin = working.FindLeg(l.pairUid);
            if (twin != null) twin.thickness = l.thickness;
            Rebuild();
        }

        static bool IsArm(CreaturePart p) => p != null && CreaturePartCatalog.Get(p.id) is { grab: true };

        /// Makes a pair of arms thicker (by > 0) or thinner, hands and all.
        public void ThickenArm(CreaturePart p, float by)
        {
            if (!IsArm(p)) return;
            working.ShapeArm(p.uid, p.Elbow, p.Hand, p.Thickness + by);
            Rebuild();
        }

        /// Moves an elbow or a hand by an amount in the body's space (named by either arm; the twin is the mirror image).
        /// Pulling the hand makes the whole arm longer or shorter and keeps its bend.
        public void MoveArmJoint(int uid, int joint, Vector3 by)
        {
            var p = working.Find(uid);
            if (!IsArm(p)) return;
            by = body.ArmSpace(p, by);
            Vector3 elbow = p.Elbow, hand = p.Hand;
            if (joint == 1) elbow += by;
            else
            {
                // (The same arm, turned and made bigger or smaller.)
                var to = hand + by;
                elbow = Quaternion.FromToRotation(hand, to) * elbow * (Mathf.Max(0.08f, to.magnitude) / Mathf.Max(0.08f, hand.magnitude));
                hand = to;
            }
            working.ShapeArm(uid, elbow, hand, p.Thickness);
            // Never through the floor.
            var up = body.OffTheGround(p);
            working.ShapeArm(uid, up.Elbow, up.Hand, up.Thickness);
            Rebuild();
        }

        /// Moves a pair of arms to a new spot on the body (named by either arm).
        public void MoveShoulder(int uid, float along, float around)
        {
            var p = working.Find(uid);
            if (!IsArm(p)) return;
            (along, around) = Settle(CreaturePartCatalog.Get(p.id), along, around);
            var twin = working.Find(p.pairUid);
            // (A pair stays a pair: neither goes onto the middle line.)
            if (twin != null) around = (p.Left ? -1f : 1f) * Mathf.Clamp(Mathf.Abs(Mathf.DeltaAngle(0f, around)), MiddleSnap, 180f - MiddleSnap);
            p.along = along;
            p.around = around;
            if (twin != null) { twin.along = along; twin.around = -around; }
            Rebuild();
        }

        /// The arms with handles: one of each pair (the right-hand one), and arms on their own.
        IEnumerable<CreaturePart> HandledArms()
        {
            foreach (var p in working.parts) if (IsArm(p) && (p.pairUid == 0 || !p.Left)) yield return p;
        }

        /// Makes section i fatter (by > 0) or thinner, keeping its shape.
        public void Fatten(int i, float by)
        {
            if (i < 0 || i >= working.sections.Count) return;
            var s = working.sections[i];
            float h = Mathf.Clamp(s.height + by, FishDesign.MinRadius, FishDesign.MaxRadius);
            float k = h / Mathf.Max(0.01f, s.height);
            s.height = h;
            s.width = Mathf.Clamp(s.width * k, FishDesign.MinRadius, FishDesign.MaxRadius);
            Rebuild();
        }

        /// Bends the spine: raises (by > 0) or lowers section i.
        public void Bend(int i, float by) => PullSection(i, working.SectionAt(i) + new Vector2(by, 0f));

        /// Pulls section i of the spine to a place in the torso's space (x up, y forward); the rest follows like a rope. It goes as
        /// far that way as it can with the feet on the ground, the legs reaching and the belly off the floor.
        public void PullSection(int i, Vector2 to)
        {
            if (i < 0 || i >= working.sections.Count) return;
            var from = working.SectionAt(i);
            if ((to - from).sqrMagnitude < 1e-8f) return;
            float lift = body.Lift;
            var spine = working.sections.ConvertAll(s => new Vector2(s.rise, s.shift));
            var bones = working.legs.ConvertAll(l => (l.knee, l.foot));
            bool Try(Vector2 at)
            {
                working.DragSection(i, at, -lift);
                body.Build(working);
                // The body had to go up or down to make room for the legs or the belly: too far.
                if (Mathf.Abs(body.Lift - lift) < 0.004f) return true;
                for (int k = 0; k < spine.Count; k++) { working.sections[k].rise = spine[k].x; working.sections[k].shift = spine[k].y; }
                for (int k = 0; k < bones.Count; k++) { working.legs[k].knee = bones[k].knee; working.legs[k].foot = bones[k].foot; }
                working.lift = lift;
                return false;
            }
            var by = to - from;
            // All the way, some of the way, or at least forward or back.
            if (!Try(to) && !Try(from + by * 0.5f) && !Try(from + by * 0.2f)) Try(from + new Vector2(0f, by.y));
            Rebuild();
        }

        public bool Stretch(int by)
        {
            if (!working.Lengthen(by)) return false;
            Rebuild();
            return true;
        }

        /// Raises (by > 0) or lowers the body; planted feet stay on the floor, so the legs get longer or shorter.
        public void Raise(float by)
        {
            working.lift = Mathf.Max(0.01f, body.Lift + by);
            Rebuild();
        }

        /// Moves a pair of legs to a new spot on the body (named by either leg).
        public void MoveHip(int legUid, float along, float around)
        {
            var l = working.FindLeg(legUid);
            if (l == null) return;
            if (l.Left) l = working.FindLeg(l.pairUid) ?? l;
            (along, around) = Settle(CreaturePartCatalog.Get("leg"), along, around);
            l.along = along;
            l.around = Mathf.Abs(around);
            var twin = working.FindLeg(l.pairUid);
            if (twin != null) { twin.along = along; twin.around = -Mathf.Abs(around); }
            Rebuild();
        }

        /// A foot let go this close to the floor stands on it.
        public const float FloorSnap = 0.03f;

        /// Moves a knee or a foot by an amount in the body's space (named by either leg; the twin is the mirror image).
        /// A foot dragged down to the floor stands on it; dragged up off the floor, it's lifted and stays there.
        public void MoveJoint(int legUid, int joint, Vector3 by)
        {
            var l = working.FindLeg(legUid);
            if (l == null) return;
            if (l.Left) { l = working.FindLeg(l.pairUid) ?? l; by.x = -by.x; }
            if (joint == 1) working.ShapeLeg(l.uid, l.knee + by, l.foot);
            else
            {
                var foot = l.foot + by;
                float floor = -(body.Lift + body.Surface(l.along, l.around, out _).y);
                l.planted = foot.y <= floor + FloorSnap;
                if (l.planted) foot.y = floor;
                working.ShapeLeg(l.uid, l.knee, foot);
            }
            Rebuild();
        }

        // ---------- Pointing at the creature ----------

        /// Where a ray from the camera first meets the creature's skin, as along (0 tail tip .. 1 nose tip) and around (degrees).
        public bool HitBody(Ray worldRay, out float along, out float around)
        {
            along = around = 0f;
            var t = body.Torso;
            var o = t.InverseTransformPoint(worldRay.origin);
            var dir = t.InverseTransformDirection(worldRay.direction).normalized;
            // Only where the ray goes through the box round the skin.
            var room = body.Skin.Extent;
            room.Expand(0.05f);
            float step = 0.01f, start = 0f, stop = room.size.magnitude;
            if (!room.Contains(o) && !room.IntersectRay(new Ray(o, dir), out start)) return false;
            float prev = Mathf.Max(0f, start - step);
            for (float d = start; d < start + stop; d += step)
            {
                if (body.Inside(o + dir * d) > 0f) { prev = d; continue; }
                float lo = prev, hi = d;
                for (int k = 0; k < 10; k++) { float m = (lo + hi) * 0.5f; if (body.Inside(o + dir * m) <= 0f) hi = m; else lo = m; }
                var p = o + dir * hi;
                (along, around) = body.SkinAt(p);
                return true;
            }
            return false;
        }

        /// The part under the cursor (not legs).
        public CreaturePart PartUnder(Ray ray)
        {
            float best = float.MaxValue;
            CreaturePart hit = null;
            foreach (var p in working.parts)
            {
                var t = body.PartModel(p.uid);
                if (t == null) continue;
                var b = new Bounds(t.position, Vector3.zero);
                foreach (var r in t.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                if (b.IntersectRay(ray, out float d) && d < best) { best = d; hit = p; }
            }
            return hit;
        }

        /// The part whose model is really under the cursor (or a hair's breadth from it) and in front of the body, or null.
        public CreaturePart PartTouched(Vector2 screen)
        {
            var cam = game.cam.Cam;
            float slack = 5f * Mathf.Max(0.6f, Screen.height / 1080f);
            foreach (var off in new[] { Vector2.zero, Vector2.left, Vector2.right, Vector2.up, Vector2.down })
            {
                var ray = cam.ScreenPointToRay(screen + off * slack);
                float best = HitBody(ray, out float a, out float r)
                    ? Vector3.Dot(body.Torso.TransformPoint(body.Surface(a, r, out _)) - ray.origin, ray.direction) + 0.04f : float.MaxValue;
                CreaturePart hit = null;
                foreach (var p in working.parts)
                {
                    var t = body.PartModel(p.uid);
                    if (t == null) continue;
                    foreach (var f in t.GetComponentsInChildren<MeshFilter>())
                    {
                        if (f.sharedMesh == null || !f.GetComponent<Renderer>().bounds.IntersectRay(ray)) continue;
                        float d = HitMesh(f, ray);
                        if (d < best) { best = d; hit = p; }
                    }
                }
                if (hit != null) return hit;
            }
            return null;
        }

        static readonly List<Vector3> hitPoints = new List<Vector3>();
        static readonly List<int> hitCorners = new List<int>();

        /// How far along the ray it first meets this model (float.MaxValue if it misses).
        static float HitMesh(MeshFilter f, Ray ray)
        {
            var o = f.transform.InverseTransformPoint(ray.origin);
            var dir = f.transform.InverseTransformVector(ray.direction);
            f.sharedMesh.GetVertices(hitPoints);
            float best = float.MaxValue;
            for (int m = 0; m < f.sharedMesh.subMeshCount; m++)
            {
                f.sharedMesh.GetTriangles(hitCorners, m);
                for (int i = 0; i < hitCorners.Count; i += 3)
                {
                    Vector3 a = hitPoints[hitCorners[i]], e1 = hitPoints[hitCorners[i + 1]] - a, e2 = hitPoints[hitCorners[i + 2]] - a;
                    var h = Vector3.Cross(dir, e2);
                    float det = Vector3.Dot(e1, h);
                    if (Mathf.Abs(det) < 1e-12f) continue;
                    var s = o - a;
                    float u = Vector3.Dot(s, h) / det;
                    if (u < 0f || u > 1f) continue;
                    var q = Vector3.Cross(s, e1);
                    float v = Vector3.Dot(dir, q) / det;
                    if (v < 0f || u + v > 1f) continue;
                    // (dir was only turned and scaled with the model, so this is the distance in the world too.)
                    float d = Vector3.Dot(e2, q) / det;
                    if (d > 0f && d < best) best = d;
                }
            }
            return best;
        }

        /// What the cursor picks here: a part sitting over the spine comes before the spine's dots, so it can always be
        /// taken off or moved; the dot is there again just beside it.
        public (int handle, CreaturePart part) DotOrPart(Vector2 screen)
        {
            int handle = HandleAt(screen);
            if (handle < 0 || handle >= 100) return (handle, null);
            var part = PartTouched(screen);
            return part != null ? (-1, part) : (handle, null);
        }

        /// The leg under the cursor (any bone or its foot), or null.
        public CreatureLeg LegUnder(Ray ray)
        {
            float best = float.MaxValue;
            CreatureLeg hit = null;
            foreach (var l in working.legs)
            {
                var (hip, knee, foot) = body.LegJoints(l.uid);
                float r = 0.12f * l.thickness;
                foreach (var (a, b) in new[] { (hip, knee), (knee, foot) })
                {
                    float d = RayToSegment(ray, a, b, out float along);
                    if (d < r && along < best) { best = along; hit = l; }
                }
            }
            return hit;
        }

        static float RayToSegment(Ray ray, Vector3 a, Vector3 b, out float rayT)
        {
            float bestD = float.MaxValue;
            rayT = 0f;
            for (int i = 0; i <= 12; i++)
            {
                var p = Vector3.Lerp(a, b, i / 12f);
                float t = Mathf.Max(0f, Vector3.Dot(p - ray.origin, ray.direction));
                float d = Vector3.Distance(ray.origin + ray.direction * t, p);
                if (d < bestD) { bestD = d; rayT = t; }
            }
            return bestD;
        }

        // ---------- Handles ----------

        void RebuildHandles()
        {
            while (dots.Count < working.sections.Count) dots.Add(Handle(stage, "section dot", false));
            for (int i = 0; i < dots.Count; i++) dots[i].gameObject.SetActive(false);
            int need = 0;
            foreach (var l in working.legs) if (!l.Left) need += 3;
            foreach (var _ in HandledArms()) need += 3;
            while (legHandles.Count < need) legHandles.Add((Handle(stage, "leg handle", false), default));
            int k = 0;
            foreach (var l in working.legs)
            {
                if (l.Left) continue;
                for (int j = 0; j < 3; j++) { legHandles[k] = (legHandles[k].t, new LegHandle { uid = l.uid, joint = j }); k++; }
            }
            foreach (var p in HandledArms())
                for (int j = 0; j < 3; j++) { legHandles[k] = (legHandles[k].t, new LegHandle { uid = p.uid, joint = j, arm = true }); k++; }
            for (int i = 0; i < legHandles.Count; i++) legHandles[i].t.gameObject.SetActive(i < need);
            for (int i = need; i < legHandles.Count; i++) legHandles[i] = (legHandles[i].t, default);
            PlaceHandles(-1, default, null);
        }

        /// Where section i's dot sits: on the skin, on the side facing the camera (so it looks like it's in the body).
        public Vector3 DotWorld(int i)
        {
            var skin = body.Skin.transform;
            float z = body.Skin.SectionZ(i);
            // The way to the camera, across the spine there.
            var toCam = Quaternion.Inverse(body.Skin.Turn(z)) * (skin.InverseTransformPoint(game.cam.Cam.transform.position) - body.Skin.Bend(new Vector3(0f, 0f, z)));
            var flat = new Vector2(toCam.x, toCam.y);
            if (flat.sqrMagnitude < 1e-6f) flat = Vector2.up;
            flat.Normalize();
            var r = body.Skin.RadiiAt(z);
            float ry = flat.y < 0f ? r.y * 0.88f : r.y;
            float t = 1f / Mathf.Sqrt((flat.x * flat.x) / (r.x * r.x) + (flat.y * flat.y) / (ry * ry));
            return skin.TransformPoint(body.Skin.Bend(new Vector3(flat.x * t * 0.98f, flat.y * t * 0.98f, z)));
        }

        /// The section of the spine nearest to a spot on the body.
        public int SectionNear(float along)
        {
            float z = Mathf.Lerp(body.TailZ, body.HeadZ, along);
            int best = 0;
            for (int i = 1; i < working.sections.Count; i++)
                if (Mathf.Abs(body.Skin.SectionZ(i) - z) < Mathf.Abs(body.Skin.SectionZ(best) - z)) best = i;
            return best;
        }

        /// Of a pair of legs (named by the right one), the leg on the side the camera is looking at: its handles are shown on it.
        public CreatureLeg VisibleLeg(int rightUid)
        {
            var r = working.FindLeg(rightUid);
            if (r == null || game == null || game.cam == null) return r;
            var camLocal = body.Torso.InverseTransformPoint(game.cam.Cam.transform.position);
            var twin = working.FindLeg(r.pairUid);
            return camLocal.x < 0f && twin != null ? twin : r;
        }

        /// The same for a pair of arms.
        public CreaturePart VisibleArm(int rightUid)
        {
            var r = working.Find(rightUid);
            if (r == null || r.pairUid == 0 || game == null || game.cam == null) return r;
            var camLocal = body.Torso.InverseTransformPoint(game.cam.Cam.transform.position);
            var twin = working.Find(r.pairUid);
            return twin != null && camLocal.x < 0f != r.Left ? twin : r;
        }

        /// Where a leg handle is drawn: on the joint of the leg facing the camera, nudged toward the camera so it isn't hidden in the bone or body.
        public Vector3 LegHandleWorld(LegHandle h)
        {
            var at = LegJointWorld(h);
            var toCam = game.cam.Cam.transform.position - at;
            return at + toCam.normalized * (h.joint == 0 ? 0.16f : 0.1f);
        }

        /// The joint itself (not nudged).
        public Vector3 LegJointWorld(LegHandle h)
        {
            if (h.arm)
            {
                var arm = VisibleArm(h.uid);
                var (shoulder, elbow, hand) = body.ArmJoints(arm != null ? arm.uid : h.uid);
                return h.joint == 0 ? shoulder : h.joint == 1 ? elbow : hand;
            }
            var leg = VisibleLeg(h.uid);
            var (hip, knee, foot) = body.LegJoints(leg != null ? leg.uid : h.uid);
            return h.joint == 0 ? hip : h.joint == 1 ? knee : foot;
        }

        Transform lit;

        /// Lights up the part (or leg) being pointed at, and puts the last one back.
        void Point(Transform part)
        {
            if (lit == part) return;
            CreatureSkins.Light(lit, 0f);
            lit = part;
            CreatureSkins.Light(lit, 1f);
        }

        /// Places every handle. They show only near the cursor (mouse: the cursor's screen spot, or null for none).
        void PlaceHandles(int hot, LegHandle hotLeg, Vector2? mouse, bool hideDots = false)
        {
            var cam = game.cam.Cam;
            float near1 = Mathf.Max(0.6f, Screen.height / 1080f);
            bool Near(Vector3 w, float pixels)
            {
                if (!mouse.HasValue) return false;
                var s = cam.WorldToScreenPoint(w);
                return s.z > 0f && Vector2.Distance(mouse.Value, s) < pixels * near1;
            }
            for (int i = 0; i < working.sections.Count; i++)
            {
                var w = DotWorld(i);
                dots[i].position = w;
                bool near = hot == i || (!hideDots && Near(w, DotShowPixels));
                dots[i].gameObject.SetActive(near);
                dots[i].localScale = Vector3.one * (hot == i ? 0.085f : 0.055f);
                Tint(dots[i], hot == i ? CreatorLook.Sun : HandleColor);
            }
            var t = body.Skin.transform;
            headArrow.position = t.TransformPoint(body.Skin.Bend(new Vector3(0f, 0f, body.HeadZ + 0.55f)));
            headArrow.rotation = t.rotation * body.Skin.Turn(body.HeadZ);
            tailArrow.position = t.TransformPoint(body.Skin.Bend(new Vector3(0f, 0f, body.TailZ - 0.75f)));
            tailArrow.rotation = t.rotation * body.Skin.Turn(body.TailZ) * Quaternion.Euler(0f, 180f, 0f);
            heightArrow.position = body.Torso.TransformPoint(new Vector3(0f, body.Skin.Extent.max.y + 0.3f, body.Skin.Extent.center.z));
            heightArrow.rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            Tint(headArrow, hot == 100 ? CreatorLook.Sun : HandleColor);
            Tint(tailArrow, hot == 101 ? CreatorLook.Sun : HandleColor);
            Tint(heightArrow, hot == 102 ? CreatorLook.Sun : HandleColor);
            headArrow.gameObject.SetActive(hot == 100 || Near(headArrow.position, ArrowShowPixels));
            tailArrow.gameObject.SetActive(hot == 101 || Near(tailArrow.position, ArrowShowPixels));
            heightArrow.gameObject.SetActive(hot == 102 || (dragHandle < 0 && (hot >= 0 && hot < 100 || Near(heightArrow.position, ArrowShowPixels))));
            foreach (var (tr, h) in legHandles)
            {
                if (!h.Valid) continue;
                bool isHot = hotLeg.uid == h.uid && hotLeg.joint == h.joint;
                tr.position = LegHandleWorld(h);
                tr.localScale = Vector3.one * (isHot ? 0.095f : 0.065f);
                Tint(tr, isHot ? CreatorLook.Sun : HandleColor);
                bool show = hotLeg.uid == h.uid;
                for (int j = 0; j < 3 && !show; j++) show = Near(LegJointWorld(new LegHandle { uid = h.uid, joint = j, arm = h.arm }), LegShowPixels);
                tr.gameObject.SetActive(show);
            }
        }

        static void Tint(Transform t, Color c) => CellAssets.Tint(t.GetComponent<Renderer>(), c);

        float Reach => 22f * Mathf.Max(0.6f, Screen.height / 1080f);

        /// The spine handle closest to the cursor on the screen (-1 if none in reach): a section's dot, or an end arrow.
        public int HandleAt(Vector2 screen)
        {
            var cam = game.cam.Cam;
            int best = -1;
            float bestD = Reach;
            void Try(Vector3 world, int id)
            {
                var s = cam.WorldToScreenPoint(world);
                if (s.z <= 0f) return;
                float d = Vector2.Distance(screen, s);
                if (d < bestD) { bestD = d; best = id; }
            }
            for (int i = 0; i < working.sections.Count; i++) Try(DotWorld(i), i);
            Try(headArrow.position, 100);
            Try(tailArrow.position, 101);
            Try(heightArrow.position, 102);
            return best;
        }

        /// Is this leg handle on the screen? (for the checks)
        public bool LegHandleShowing(int uid, int joint) => legHandles.Exists(e => e.h.uid == uid && e.h.joint == joint && e.t.gameObject.activeSelf);

        public bool DotShowing(int i) => i >= 0 && i < dots.Count && dots[i].gameObject.activeSelf;

        /// Shows or hides the spine dots as if the cursor were at a screen spot (for the checks and pictures).
        public void HoverAt(Vector2 screen) => PlaceHandles(-1, default, screen);

        public LegHandle LegHandleAt(Vector2 screen)
        {
            var cam = game.cam.Cam;
            LegHandle best = default;
            float bestD = Reach;
            foreach (var (tr, h) in legHandles)
            {
                if (!h.Valid) continue;
                var s = cam.WorldToScreenPoint(LegHandleWorld(h));
                if (s.z <= 0f) continue;
                float d = Vector2.Distance(screen, s) - h.joint * 2f;
                if (d < bestD) { bestD = d; best = h; }
            }
            return best;
        }

        public Vector2 HandleScreen(int id)
        {
            var w = id == 100 ? headArrow.position : id == 101 ? tailArrow.position : id == 102 ? heightArrow.position : DotWorld(id);
            return game.cam.Cam.WorldToScreenPoint(w);
        }

        public Vector2 LegHandleScreen(int uid, int joint) => game.cam.Cam.WorldToScreenPoint(LegHandleWorld(new LegHandle { uid = uid, joint = joint, arm = working.Find(uid) != null }));

        // ---------- Info ----------

        public void Refresh()
        {
            if (working == null) return;
            dnaText.text = budget.ToString();
            mirrorLabel.text = mirror ? "Mirror on" : "Mirror off";
            CreatorLook.Lit(walkBtn, testWalk);
            undoBtn.interactable = CanUndo;
            redoBtn.interactable = CanRedo;
            foreach (var (b, v) in textureButtons) CreatorLook.Lit(b, working.bodyTexture == v);
            foreach (var (b, v) in shapeButtons) CreatorLook.Lit(b, working.shape == v);
            bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f;
            foreach (var (c, ring) in bodySwatches) ring.color = Same(c, working.bodyColor) ? CreatorLook.Coral : Color.clear;
            bool auto = working.accentColor.a < 0.5f;
            foreach (var (c, ring) in accentSwatches) ring.color = (c.a < 0.5f ? auto : !auto && Same(c, working.accentColor)) ? CreatorLook.Coral : Color.clear;
            var picked = working.Clone();
            picked.accentColor = new Color(0f, 0f, 0f, 0f);
            autoAccent.color = picked.Accent;
            foreach (var (p, ring, face, marks) in patternButtons)
            {
                ring.color = working.Pattern == p ? CreatorLook.Coral : Color.clear;
                face.color = working.bodyColor;
                marks.color = working.Accent;
            }
            foreach (var (k, bg, label) in kindButtons)
            {
                bool on = entry != null && entry.kind == k;
                bg.color = on ? CreatorLook.Coral : CreatorLook.Tile;
                label.color = on ? CreatorLook.OnCoral : CreatorLook.Ink;
            }
            foreach (var t in tiles)
            {
                bool have = Unlocked(t.def), afford = Cost(t.def) <= budget;
                t.padlock.gameObject.SetActive(!have);
                t.cost.gameObject.SetActive(have && !MakerMode && t.def.cost > 0);
                t.cost.color = afford ? CreatorLook.Panel : CreatorLook.Coral;
                t.costText.color = afford ? CreatorLook.Ink : CreatorLook.OnCoral;
                // Parts not found yet are dark shapes; the one you point at is bright.
                float dim = have ? 1f : 0.62f;
                t.bg.color = t == pointed ? CreatorLook.Sun : new Color(CreatorLook.Tile.r * dim, CreatorLook.Tile.g * dim, CreatorLook.Tile.b * dim, 1f);
                if (t.pic != null) t.pic.color = have ? (afford ? Color.white : new Color(1f, 1f, 1f, 0.55f)) : new Color(dim, dim, dim, 1f);
            }
            var s = CreatureStats.From(working);
            dietText.text = s.diet switch
            {
                Diet.Herbivore => "Eats fruit and berries",
                Diet.Carnivore => "Eats meat",
                Diet.Omnivore => "Eats plants and meat",
                _ => "Needs a mouth to eat",
            };
            dietText.color = s.diet == Diet.None ? CreatorLook.Warn : CreatorLook.Ink;
            string legs = s.legPairs == 0 ? "No legs: it slithers (slow)" : s.legPairs + (s.legPairs == 1 ? " pair of legs" : " pairs of legs");
            if (s.grab) legs += ", arms";
            if (s.sight <= 0f) legs += ".  Blind: add an eye";
            legsText.text = legs;
            legsText.color = s.sight > 0f && s.legPairs > 0 ? CreatorLook.Muted : CreatorLook.Warn;
            bool blocked = !MakerMode && s.diet == Diet.None;
            doneBtn.GetComponent<Image>().color = blocked ? CreatorLook.Tile : CreatorLook.Coral;
            doneBtn.GetComponentInChildren<Text>().color = blocked ? CreatorLook.Muted : CreatorLook.OnCoral;
            foreach (var (stat, fill, value) in meters)
            {
                float v, max;
                switch (stat)
                {
                    case "Speed": v = s.speed; max = 8f; break;
                    case "Jump": v = s.jump; max = 9f; break;
                    case "Bite": v = s.Attack; max = 1.6f; break;
                    case "Sing": v = s.sing; max = 2.5f; break;
                    case "Dance": v = s.dance; max = 2.5f; break;
                    case "Pose": v = s.pose; max = 3f; break;
                    default: v = s.glide; max = 1.6f; break;
                }
                UiKit.SetMeter(fill, v / max, 0f);
                value.text = stat == "Glide" ? (v <= 0f ? "No" : v > 1.2f ? "Far" : "Yes") : v.ToString("0.0");
            }
        }

        public string InfoText => infoText.text;

        // ---------- Mouse ----------

        void Update()
        {
            if (!open) return;
            var mouse = Mouse.current;
            if (mouse == null) return;
            var cam = game.cam.Cam;
            Vector2 mp = mouse.position.ReadValue();
            bool overUi = game.PointerOverUI;
            var ray = cam.ScreenPointToRay(mp);
            float along = 0f, around = 0f;
            bool onBody = !overUi && HitBody(ray, out along, out around);
            body.walk = Mathf.MoveTowards(body.walk, testWalk ? 1f : 0f, Time.deltaTime * 2f);
            body.bounce = Mathf.MoveTowards(body.bounce, 0f, Time.deltaTime * 1.8f);
            if (body.move != 0 && body.moveTime > TryTime) body.move = 0;
            body.Tick(Time.deltaTime, 2.5f);
            // It watches the cursor.
            body.lookAt = overUi && held == null ? (Vector3?)null : ray.GetPoint(Vector3.Distance(cam.transform.position, body.transform.position) * 0.55f);
            body.Animate(Time.time);

            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) DropHeld();
            bool busy = held != null || DraggingBody || dragLeg.Valid || dragHandle >= 0;
            if (kb != null && !busy && !nameField.isFocused && (kb.ctrlKey.isPressed || kb.leftCommandKey.isPressed))
            {
                if (kb.yKey.wasPressedThisFrame || (kb.zKey.wasPressedThisFrame && kb.shiftKey.isPressed)) Redo();
                else if (kb.zKey.wasPressedThisFrame) Undo();
            }
            // One drag, or one run of scrolling, is one step to undo.
            if (changed && !busy && Time.unscaledTime - changedAt > 0.3f) { Record(); Refresh(); }

            if (held != null) StepHeld(mouse, ray, overUi, onBody, along, around);
            else if (DraggingBody) StepBodyDrag(mouse, ray);
            else if (dragLeg.Valid) StepLegDrag(mouse, ray, onBody, along, around);
            else if (dragHandle >= 0) StepSpineDrag(mouse, mp, ray, cam);
            else StepHover(mouse, mp, ray, overUi, onBody, along, around);

            bool warn = Time.unscaledTime < warnUntil;
            if (warn) infoText.text = NoMouth;
            infoText.color = warn ? CreatorLook.Warn : CreatorLook.Ink;

            if (!mouse.leftButton.isPressed) orbiting = false;
            if (orbiting)
            {
                var d = mouse.delta.ReadValue();
                yaw += d.x * 0.3f;
                pitch = Mathf.Clamp(pitch - d.y * 0.2f, 1f, 60f);
                PlaceCamera();
            }
            lastMouse = mp;
        }

        /// Puts the dragged part on the cursor: snapped onto the body (or a leg, for a foot) when over it, otherwise
        /// hanging in the air under the cursor.
        public void MoveGhost(Ray ray, bool onBody, float along, float around, CreatureLeg leg)
        {
            if (held == null || ghostA == null) return;
            var cam = game.cam.Cam;
            ghostA.gameObject.SetActive(true);
            if (ghostB != null) ghostB.gameObject.SetActive(false);
            var torso = body.Torso;
            if (held.def.group == CreaturePartGroup.Feet && leg != null)
            {
                var foot = body.LegJoints(leg.uid).foot;
                ghostA.SetPositionAndRotation(foot + Vector3.up * 0.02f, torso.rotation);
                return;
            }
            if (onBody && held.def.group != CreaturePartGroup.Feet)
            {
                var (a, r) = Settle(held.def, along, around);
                if (held.def.group == CreaturePartGroup.Legs)
                {
                    // The leg hangs from the hip spot, foot toward the floor.
                    var hip = torso.TransformPoint(body.Surface(a, r, out _));
                    ghostA.SetPositionAndRotation(hip - Vector3.up * 0.62f, torso.rotation);
                    return;
                }
                var (pos, rot) = body.Mount(new CreaturePart { id = held.def.id, along = a, around = r });
                ghostA.SetPositionAndRotation(torso.TransformPoint(pos), torso.rotation * rot);
                ghostA.localScale = Vector3.one * held.scale * body.PartSize;
                if (mirror && !OnMiddle(r) && ghostB != null)
                {
                    var (pos2, rot2) = body.Mount(new CreaturePart { id = held.def.id, along = a, around = -r });
                    ghostB.SetPositionAndRotation(torso.TransformPoint(pos2), torso.rotation * rot2);
                    ghostB.localScale = ghostA.localScale;
                    ghostB.gameObject.SetActive(true);
                }
                return;
            }
            // In the air, as far off as the creature, facing the camera.
            float dist = Vector3.Distance(cam.transform.position, StagePos + Vector3.up * body.Height * 0.5f) * 0.85f;
            ghostA.SetPositionAndRotation(ray.GetPoint(dist), Quaternion.LookRotation(-cam.transform.forward, cam.transform.up));
            if (held.def.group != CreaturePartGroup.Legs && held.def.group != CreaturePartGroup.Feet)
                ghostA.localScale = Vector3.one * held.scale * body.PartSize;
        }

        /// The dragged part's model (for the checks), or null.
        public Transform GhostModel => ghostA;

        void StepHeld(Mouse mouse, Ray ray, bool overUi, bool onBody, float along, float around)
        {
            var leg = !overUi ? LegUnder(ray) : null;
            MoveGhost(ray, onBody, along, around, leg);
            bool drop = held.dragging ? mouse.leftButton.wasReleasedThisFrame : mouse.leftButton.wasPressedThisFrame && !overUi;
            if (mouse.rightButton.wasPressedThisFrame) DropHeld();
            else if (drop) LetGo(onBody, along, around, leg);
        }

        /// Starts a drag in the world: a flat plane facing the camera through a point.
        void BeginPlaneDrag(Vector3 at)
        {
            dragPlane = new Plane(-game.cam.Cam.transform.forward, at);
            dragLast = at;
        }

        /// How far the cursor has moved on the drag plane since last time (in the world).
        public Vector3 PlaneDelta(Ray ray)
        {
            if (!dragPlane.Raycast(ray, out float enter)) return Vector3.zero;
            var p = ray.GetPoint(enter);
            var d = p - dragLast;
            dragLast = p;
            return d;
        }

        /// Starts raising or lowering the body from a spot on it.
        public void BeginBodyDrag(Vector3 at)
        {
            DraggingBody = true;
            BeginPlaneDrag(at);
        }

        void StepBodyDrag(Mouse mouse, Ray ray)
        {
            var d = PlaneDelta(ray);
            if (Mathf.Abs(d.y) > 1e-5f) Raise(d.y);
            var (min, max) = body.LiftRange();
            infoText.text = "Body height " + body.Lift.ToString("0.00") + " m (" + min.ToString("0.0") + " to " + max.ToString("0.0") + "). Longer legs run faster and jump higher.";
            if (!mouse.leftButton.isPressed) { DraggingBody = false; PlaceCamera(); }
            PlaceHandles(DraggingBody ? 102 : -1, default, null);
        }

        void StepLegDrag(Mouse mouse, Ray ray, bool onBody, float along, float around)
        {
            if (dragLeg.arm)
            {
                if (dragLeg.joint == 0) { if (onBody) MoveShoulder(dragLeg.uid, along, VisibleArm(dragLeg.uid).Left == working.Find(dragLeg.uid).Left ? around : -around); }
                else
                {
                    var by = body.Torso.InverseTransformVector(PlaneDelta(ray));
                    if (by.sqrMagnitude > 1e-8f) MoveArmJoint(VisibleArm(dragLeg.uid).uid, dragLeg.joint, by);
                }
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f) ThickenArm(working.Find(dragLeg.uid), wheel > 0 ? 0.1f : -0.1f);
                infoText.text = dragLeg.joint == 0 ? "Slide the shoulder over the body to move the arms. Let go to keep them there."
                    : dragLeg.joint == 1 ? "Elbow: bend the arm." : "Hand: pull it out to make the arm longer, push it in to make it shorter.";
            }
            else if (dragLeg.joint == 0)
            {
                if (onBody) MoveHip(dragLeg.uid, along, around);
                infoText.text = "Slide the hip over the body to move the legs. Let go to keep them there.";
            }
            else
            {
                var by = body.Torso.InverseTransformVector(PlaneDelta(ray));
                if (by.sqrMagnitude > 1e-8f) MoveJoint(VisibleLeg(dragLeg.uid).uid, dragLeg.joint, by);
                var l = working.FindLeg(dragLeg.uid);
                infoText.text = dragLeg.joint == 1 ? "Knee: bend the leg."
                    : l.planted ? "Foot: on the ground. Drag it up to lift it. To make the legs longer, drag the arrow above the back up."
                    : "Foot: lifted off the ground. Drag it back down to stand on it.";
            }
            if (!mouse.leftButton.isPressed) { dragLeg = default; PlaceCamera(); }
            PlaceHandles(-1, dragLeg, null);
        }

        void StepSpineDrag(Mouse mouse, Vector2 mp, Ray ray, Camera cam)
        {
            var delta = mp - lastMouse;
            if (dragHandle < 100)
            {
                // That part of the spine goes where the cursor goes.
                PullTo(ray);
                infoText.text = "Drag it anywhere: up, down, forward or back. Scroll to make the body thicker or thinner there.";
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f) Fatten(dragHandle, scroll > 0 ? 0.03f : -0.03f);
            }
            else
            {
                var end = dragHandle == 100 ? headArrow.position : tailArrow.position;
                var outward = dragHandle == 100 ? headArrow.forward : tailArrow.forward;
                var a = (Vector2)cam.WorldToScreenPoint(end);
                var b = (Vector2)cam.WorldToScreenPoint(end + outward);
                var axis = b - a;
                if (axis.sqrMagnitude > 1f)
                {
                    dragStretch += Vector2.Dot(delta, axis.normalized) / axis.magnitude;
                    if (dragStretch > FishDesign.Gap * 0.8f) { if (Stretch(1)) PlaceCamera(); dragStretch = 0f; }
                    else if (dragStretch < -FishDesign.Gap * 0.8f) { if (Stretch(-1)) PlaceCamera(); dragStretch = 0f; }
                }
                infoText.text = "Body: " + working.sections.Count + " sections (" + FishDesign.MinSections + " to " + FishDesign.MaxSections + "). Let go to keep it.";
            }
            if (!mouse.leftButton.isPressed) EndSpineDrag();
            PlaceHandles(dragHandle, default, mp);
        }

        /// Starts dragging a leg's handle: knees and feet move in a flat plane facing the camera.
        public void BeginLegDrag(LegHandle h)
        {
            dragLeg = h;
            BeginPlaneDrag(LegJointWorld(h));
        }

        /// Starts dragging the spine at a dot, or at the spot on the body that is held (or stretching it, at an arrow).
        public void BeginSpineDrag(int i, Vector3? held = null)
        {
            if (i == 102) { BeginBodyDrag(heightArrow.position); return; }
            dragHandle = i;
            dragStretch = 0f;
            if (i >= 100) return;
            dragTo = working.SectionAt(i);
            BeginPlaneDrag(held ?? DotWorld(i));
            // The spine stays in the creature's middle: seen from the side, it moves in the flat plane along the body, so it keeps
            // right under the cursor.
            var across = body.Torso.right;
            if (Mathf.Abs(Vector3.Dot(across, game.cam.Cam.transform.forward)) > 0.35f) dragPlane = new Plane(across, dragLast);
        }

        /// The held part of the spine follows the cursor.
        public void PullTo(Ray ray)
        {
            var by = body.Torso.InverseTransformVector(PlaneDelta(ray));
            dragTo += new Vector2(by.y, by.z);
            PullSection(dragHandle, dragTo);
        }

        /// Lets go of the spine; the creature is put back in the middle of the stand.
        public void EndSpineDrag()
        {
            bool pulled = dragHandle >= 0 && dragHandle < 100;
            dragHandle = -1;
            if (!pulled) return;
            working.CentreSpine();
            Rebuild();
            PlaceCamera();
        }

        const string BodyHelp = "Hold and drag to pull this part of the body anywhere. Scroll to make it thicker or thinner.";

        void StepHover(Mouse mouse, Vector2 mp, Ray ray, bool overUi, bool onBody, float along, float around)
        {
            bool free = !overUi && !orbiting && Mode == EditMode.Build;
            var legH = free ? LegHandleAt(mp) : default;
            var (handle, onDot) = free && !legH.Valid ? DotOrPart(mp) : (-1, null);
            var leg = free && !legH.Valid && handle < 0 && onDot == null ? LegUnder(ray) : null;
            var hover = onDot ?? (free && !legH.Valid && handle < 0 && leg == null ? PartUnder(ray) : null);
            PlaceHandles(handle, legH, free ? mp : (Vector2?)null, onDot != null);
            var legRoot = leg != null ? body.PartModel(leg.uid) : null;
            Point(hover != null ? body.PartModel(hover.uid) : legRoot != null ? legRoot.parent : null);
            float scroll = mouse.scroll.ReadValue().y;
            if (legH.Valid)
            {
                infoText.text = legH.arm
                    ? legH.joint == 0 ? "Shoulder: drag it over the body to move this pair of arms. Scroll: thicker or thinner."
                        : legH.joint == 1 ? "Elbow: drag it to bend the arm. Scroll: thicker or thinner." : "Hand: drag it to make the arm longer or shorter. Scroll: thicker or thinner."
                    : legH.joint == 0 ? "Hip: drag it over the body to move this pair of legs."
                    : legH.joint == 1 ? "Knee: drag it to bend the leg." : "Foot: drag it up to lift it off the ground, or about to place it.";
                if (legH.arm && Mathf.Abs(scroll) > 0.01f) ThickenArm(working.Find(legH.uid), scroll > 0 ? 0.1f : -0.1f);
                if (mouse.leftButton.wasPressedThisFrame) BeginLegDrag(legH);
            }
            else if (handle >= 0)
            {
                infoText.text = handle == 102 ? "Drag the arrow to make your creature stand taller or lower."
                    : handle >= 100 ? "Drag the arrow to make your creature longer or shorter."
                    : BodyHelp;
                if (handle < 100 && Mathf.Abs(scroll) > 0.01f) Fatten(handle, scroll > 0 ? 0.03f : -0.03f);
                if (mouse.leftButton.wasPressedThisFrame) BeginSpineDrag(handle);
            }
            else if (leg != null)
            {
                var foot = CreaturePartCatalog.Get(leg.footId);
                infoText.text = (foot != null ? foot.name : "Plain foot") + " legs. Scroll: thicker or thinner. Right-click: remove. Drop a foot on them to change it.";
                if (Mathf.Abs(scroll) > 0.01f) Thicken(leg, scroll > 0 ? 0.1f : -0.1f);
                if (mouse.rightButton.wasPressedThisFrame) RemoveLegs(leg);
                else if (mouse.leftButton.wasPressedThisFrame) orbiting = true;
            }
            else if (hover != null)
            {
                var def = CreaturePartCatalog.Get(hover.id);
                infoText.text = def.grab ? def.name + ". Pull a dot: longer, shorter or bent. Scroll: thicker or thinner. Drag: move. Right-click: remove."
                    : def.name + ". Drag: move. Scroll: resize. Right-click: remove.";
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    if (def.grab) ThickenArm(hover, scroll > 0 ? 0.1f : -0.1f);
                    else Resize(hover, scroll > 0 ? 0.1f : -0.1f);
                }
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    float scale = hover.scale;
                    RemovePart(hover);
                    Pick(def, true);
                    if (held != null) { held.scale = scale; held.like = def.grab ? hover : null; }
                }
                else if (mouse.rightButton.wasPressedThisFrame) RemovePart(hover);
            }
            else if (onBody && free)
            {
                infoText.text = BodyHelp;
                int near = SectionNear(along);
                PlaceHandles(near, default, mp);
                if (Mathf.Abs(scroll) > 0.01f) Fatten(near, scroll > 0 ? 0.03f : -0.03f);
                if (mouse.leftButton.wasPressedThisFrame) BeginSpineDrag(near, body.Torso.TransformPoint(body.Surface(along, around, out _)));
            }
            else
            {
                if (!orbiting && !overUi && Time.unscaledTime > warnUntil) infoText.text = ModeHelp;
                if (mouse.leftButton.wasPressedThisFrame && !overUi) orbiting = true;
                if (!overUi && Mathf.Abs(scroll) > 0.01f)
                {
                    zoom = Mathf.Clamp(zoom * (scroll > 0 ? 0.9f : 1.1f), MinZoom, MaxZoom);
                    PlaceCamera();
                }
            }
        }
    }
}

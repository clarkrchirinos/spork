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
    /// The creature editor: the creature stands on a grassy stand. The parts are in folders on the left (mouths, eyes,
    /// legs, arms, attack, social, and more); a part dragged out sticks to the cursor until you let go, and goes on
    /// anywhere on the body. Click and drag the body up or down to make it stand higher or lower: the feet stay on the
    /// floor (unless you lift one). Each leg has three round handles, hip, knee and foot. Near the cursor, dots show on the
    /// spine: scroll on one to make the body thicker or thinner there, drag it to bend the spine. The arrows at the ends
    /// make the body longer or shorter. Parts not found yet have a padlock. The same screen is the secret species maker.
    public class CreatureEditor : MonoBehaviour
    {
        /// The stand is far off over the sea, out of sight of the island.
        public static readonly Vector3 StagePos = new Vector3(1500f, 40f, 0f);

        static readonly Color[] Swatches =
        {
            new Color(0.45f, 0.86f, 0.74f), new Color(0.45f, 0.76f, 0.96f), new Color(0.66f, 0.9f, 0.42f), new Color(1f, 0.62f, 0.74f),
            new Color(1f, 0.6f, 0.45f), new Color(0.72f, 0.6f, 0.98f), new Color(1f, 0.85f, 0.42f), new Color(0.9f, 0.95f, 0.95f),
        };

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

        public const string Help = "Drag a part onto your creature. Drag the body up or down to make it taller. Drag the round handles on a leg to shape it. Drag empty space to turn it.";
        public const string NoMouth = "Your creature needs a mouth to eat. Add one before you walk.";
        public const string Locked = "You haven't found this part yet. Make friends, win fights and dig in bone piles to find parts.";
        static readonly Color WarnRed = new Color(1f, 0.5f, 0.45f);
        static readonly Color TooDear = new Color(0.95f, 0.16f, 0.2f, 1f);
        public static readonly Color HipColor = new Color(1f, 0.85f, 0.3f), KneeColor = new Color(0.55f, 0.85f, 1f), FootColor = new Color(1f, 0.5f, 0.7f);

        class Held
        {
            public CreaturePartDef def;
            public float scale = 1f;
            public bool dragging;
        }

        class Tile
        {
            public CreaturePartDef def;
            public GameObject go;
            public Image bg, padlock;
        }

        /// A leg handle: which pair of legs (its right-hand leg's uid) and which joint (0 hip, 1 knee, 2 foot).
        public struct LegHandle
        {
            public int uid, joint;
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
        readonly List<(Button button, Text label)> folderTabs = new List<(Button, Text)>();
        /// The folder open on the left.
        public int folder;
        RectTransform partsPanel;
        readonly List<(string stat, RectTransform fill, Text value)> meters = new List<(string, RectTransform, Text)>();
        public readonly List<(Button button, BodyTexture value)> textureButtons = new List<(Button, BodyTexture)>();
        public readonly List<(Button button, FishShape value)> shapeButtons = new List<(Button, FishShape)>();
        readonly List<(CreatureKind kind, Image bg, Text label)> kindButtons = new List<(CreatureKind, Image, Text)>();
        Text dnaText, infoText, dietText, legsText, newHint, mirrorLabel, testLabel;
        InputField nameField;
        Button doneBtn;
        RectTransform dnaBox, kindBox;
        float warnUntil;
        Transform stage;

        // The spine: a dot on each section (shown when the cursor is near), an arrow at each end.
        readonly List<Transform> dots = new List<Transform>();
        Transform headArrow, tailArrow;
        /// What's being dragged on the spine: -1 nothing, 0..n-1 a section's dot (bends it), 100 the head arrow, 101 the tail arrow.
        int dragHandle = -1;
        float dragStretch;
        Vector2 lastMouse;
        /// How close (on the screen) the cursor has to be for a spine dot to show.
        public const float DotShowPixels = 90f;
        /// How far a section of the spine can be bent up or down.
        public const float MaxRise = 0.6f;

        // The leg handles: three per pair of legs, on the leg facing the camera.
        readonly List<(Transform t, LegHandle h)> legHandles = new List<(Transform, LegHandle)>();
        LegHandle dragLeg;
        /// Dragging in the world: a flat plane facing the camera, and where the cursor last met it.
        Plane dragPlane;
        Vector3 dragLast;
        /// Dragging the body up or down (how high it stands).
        public bool DraggingBody { get; private set; }

        /// "Test walk": the creature walks on the spot so you can see the legs move.
        public bool testWalk;

        // The secret species maker.
        SpeciesEntry entry;
        System.Action<SpeciesEntry> makerDone;
        public bool MakerMode => makerDone != null;
        public CreatureKind MakerKind => entry != null ? entry.kind : CreatureKind.Calm;
        public bool NewCreature { get; private set; }
        public bool IsOpen => open;
        public Canvas Canvas => canvas;

        public void Init(CreatureStageGame g)
        {
            game = g;
            stage = new GameObject("Creature editor stage").transform;
            stage.position = StagePos;

            // A round grassy stand: the creature stands on its top (y = 0).
            var stand = new GameObject("stand");
            stand.transform.SetParent(stage, false);
            stand.transform.localPosition = new Vector3(0f, -0.3f, 0f);
            stand.transform.localScale = new Vector3(2.6f, 0.3f, 2.6f);
            stand.AddComponent<MeshFilter>().sharedMesh = MeshKit.Cached("creatureStand", b =>
                MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, -1f, 0f), new Vector3(-90f, 0f, 0f), Vector3.one), 28, 1f, 2f, 1f));
            var sr = stand.AddComponent<MeshRenderer>();
            sr.sharedMaterial = CellAssets.part;
            CellAssets.Tint(sr, new Color(0.62f, 0.4f, 0.78f));
            var dirt = new GameObject("stand base");
            dirt.transform.SetParent(stage, false);
            dirt.transform.localPosition = new Vector3(0f, -0.62f, 0f);
            dirt.transform.localScale = new Vector3(2.5f, 0.35f, 2.5f);
            dirt.AddComponent<MeshFilter>().sharedMesh = MeshKit.Cached("creatureStandBase", b =>
                MeshKit.Cone(b, MeshKit.TRS(Vector3.zero, new Vector3(90f, 0f, 0f), Vector3.one), 28, 1f, 1f, 0.7f));
            var dr = dirt.AddComponent<MeshRenderer>();
            dr.sharedMaterial = CellAssets.part;
            CellAssets.Tint(dr, new Color(0.42f, 0.32f, 0.3f));

            var go = new GameObject("Editor creature");
            go.transform.SetParent(stage, false);
            body = go.AddComponent<CreatureBody>();

            headArrow = Handle(stage, "head arrow", true);
            tailArrow = Handle(stage, "tail arrow", true);
            stage.gameObject.SetActive(false);

            canvas = UiKit.MakeCanvas(gameObject, 20);
            BuildUi(canvas.transform);
            canvas.enabled = false;
        }

        static Mesh ArrowMesh => MeshKit.Cached("fishSpineArrow", b =>
        {
            MeshKit.Cone(b, Matrix4x4.identity, 4, 0.13f, 0.24f);
            MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0f, -0.13f), Vector3.zero, Vector3.one), 6, 0.045f, 0.15f, 0.045f);
        });
        static Mesh DotMesh => MeshKit.Cached("fishSpineDot", b => MeshKit.Sphere(b, Matrix4x4.identity, 8, 5));

        Transform Handle(Transform parent, string name, bool arrow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = arrow ? ArrowMesh : DotMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = CellAssets.part;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!arrow) go.transform.localScale = Vector3.one * 0.075f;
            return go.transform;
        }

        // ---------- UI ----------

        void BuildUi(Transform root)
        {
            dnaBox = UiKit.Box(root, "DNA", UiKit.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -100f), new Vector2(316f, -12f));
            UiKit.Label(dnaBox, "DNA to spend", 15, UiKit.Muted, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform
                .Place(Vector2.zero, Vector2.one, new Vector2(20f, 0f), new Vector2(-16f, -12f));
            dnaText = UiKit.Label(dnaBox, "0", 40, UiKit.Accent, TextAnchor.LowerLeft, FontStyle.Bold);
            dnaText.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(20f, 6f), new Vector2(-16f, 0f));

            // The species maker's kind picker sits where the DNA does.
            kindBox = UiKit.Box(root, "Kind", UiKit.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -100f), new Vector2(316f, -12f));
            UiKit.Label(kindBox, "Kind of creature", 15, UiKit.Muted, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform
                .Place(Vector2.zero, Vector2.one, new Vector2(20f, 0f), new Vector2(-16f, -10f));
            var kinds = new[] { CreatureKind.Shy, CreatureKind.Calm, CreatureKind.Fierce, CreatureKind.Giant };
            for (int i = 0; i < kinds.Length; i++)
            {
                var k = kinds[i];
                var b = UiKit.Btn(kindBox, k.ToString(), k.ToString(), 15, UiKit.ButtonBg, UiKit.Ink, () => { if (entry != null) entry.kind = k; Refresh(); });
                b.GetComponent<RectTransform>().Place(new Vector2(i / 4f, 0f), new Vector2((i + 1) / 4f, 0f), new Vector2(i == 0 ? 12f : 3f, 12f), new Vector2(i == 3 ? -12f : -3f, 52f));
                kindButtons.Add((k, b.GetComponent<Image>(), b.GetComponentInChildren<Text>()));
            }
            kindBox.gameObject.SetActive(false);

            var nameBox = UiKit.Rect("Name", root).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-170f, -84f), new Vector2(170f, -24f));
            var nameBg = UiKit.Box(nameBox, "input", UiKit.Panel, UiKit.Round);
            nameBg.rectTransform.Fill();
            var nameText = UiKit.Label(nameBg.transform, "", 30, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            nameText.supportRichText = false;
            nameText.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-18f, 0f));
            nameField = nameBg.gameObject.AddComponent<InputField>();
            nameField.textComponent = nameText;
            nameField.characterLimit = 24;
            nameField.targetGraphic = nameBg;
            nameField.onValueChanged.AddListener(v => { if (working != null) working.name = v; });

            var dice = UiKit.Btn(root, "Random name", "", 12, new Color(0.96f, 0.97f, 0.93f), UiKit.Ink, RollName);
            var die = dice.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-232f, -80f), new Vector2(-180f, -28f));
            foreach (var (px, py) in new[] { (0.27f, 0.27f), (0.73f, 0.27f), (0.5f, 0.5f), (0.27f, 0.73f), (0.73f, 0.73f) })
            {
                var pip = UiKit.Box(die, "pip", new Color(0.08f, 0.2f, 0.22f), UiKit.Circle);
                pip.raycastTarget = false;
                pip.rectTransform.Place(new Vector2(px, py), new Vector2(px, py), new Vector2(-5f, -5f), new Vector2(5f, 5f));
            }

            newHint = UiKit.Label(root, "Your fish has grown legs! Change it as you like, then press Walk!", 19, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            newHint.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-360f, -124f), new Vector2(360f, -92f));
            newHint.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.6f);
            newHint.gameObject.SetActive(false);

            doneBtn = UiKit.Btn(root, "Done", "Walk!", 24, UiKit.Accent, UiKit.AccentInk, Close);
            doneBtn.GetComponent<RectTransform>().Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-148f, -88f), new Vector2(-16f, -24f));
            var mirrorBtn = UiKit.Btn(root, "Mirror", "Mirror on", 19, UiKit.Panel, UiKit.Ink, () => { mirror = !mirror; Refresh(); });
            mirrorBtn.GetComponent<RectTransform>().Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-290f, -88f), new Vector2(-158f, -24f));
            mirrorLabel = mirrorBtn.GetComponentInChildren<Text>();
            var testBtn = UiKit.Btn(root, "Test walk", "Test walk", 19, UiKit.Panel, UiKit.Ink, () => { testWalk = !testWalk; Refresh(); });
            testBtn.GetComponent<RectTransform>().Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-432f, -88f), new Vector2(-300f, -24f));
            testLabel = testBtn.GetComponentInChildren<Text>();

            // Left: the folder tabs, and the open folder's parts under them.
            partsPanel = UiKit.Box(root, "Parts", UiKit.Panel, UiKit.Round).rectTransform
                .Place(Vector2.zero, new Vector2(0f, 1f), new Vector2(16f, 16f), new Vector2(316f, -112f));
            const float tabH = 36f, tabGap = 5f;
            for (int i = 0; i < Folders.Length; i++)
            {
                int row = i < 4 ? 0 : 1, col = i < 4 ? i : i - 4, perRow = row == 0 ? 4 : 3;
                float w = (300f - 24f - tabGap * (perRow - 1)) / perRow;
                float x0 = 12f + col * (w + tabGap), y0 = -10f - row * (tabH + tabGap);
                int f = i;
                var b = UiKit.Btn(partsPanel, Folders[i].name, Folders[i].name, 15, UiKit.ButtonBg, UiKit.Ink, () => OpenFolder(f));
                b.GetComponent<RectTransform>().Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x0, y0 - tabH), new Vector2(x0 + w, y0));
                folderTabs.Add((b, b.GetComponentInChildren<Text>()));
            }
            foreach (var def in CreaturePartCatalog.All) tiles.Add(MakeTile(partsPanel, def));
            UiKit.Box(partsPanel, "divider", new Color(UiKit.Muted.r, UiKit.Muted.g, UiKit.Muted.b, 0.35f)).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -TilesTop + 7f), new Vector2(-16f, -TilesTop + 9f));

            // Right: what the creature can do, its colour, skin and shape.
            var right = UiKit.Box(root, "Creature", UiKit.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(1f, 0f), Vector2.one, new Vector2(-316f, 16f), new Vector2(-16f, -112f));
            float ry = -14f;
            RectTransform Row(float h)
            {
                var r = UiKit.Rect("row", right).Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, ry - h), new Vector2(-18f, ry));
                ry -= h + 6f;
                return r;
            }
            dietText = UiKit.Label(Row(26f), "", 19, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            legsText = UiKit.Label(Row(22f), "", 15, UiKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            foreach (var stat in new[] { "Speed", "Jump", "Bite", "Sing", "Dance", "Pose", "Glide" })
            {
                var r = Row(32f);
                UiKit.Label(r, stat, 15, UiKit.Muted, TextAnchor.UpperLeft).rectTransform.Place(Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var val = UiKit.Label(r, "", 15, UiKit.Ink, TextAnchor.UpperRight, FontStyle.Bold);
                var fill = UiKit.Meter(r, UiKit.FillColor, out _);
                fill.parent.GetComponent<RectTransform>().Place(Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 12f));
                meters.Add((stat, fill, val));
            }
            ry -= 2f;
            UiKit.Label(Row(20f), "Body colour", 15, UiKit.Muted, TextAnchor.LowerLeft, FontStyle.Bold);
            for (int row = 0; row < 2; row++)
            {
                var r = Row(40f);
                for (int i = 0; i < 4; i++)
                {
                    var c = Swatches[row * 4 + i];
                    var sw = UiKit.Btn(r, "swatch", "", 10, c, Color.clear, () => SetColor(c), UiKit.Circle);
                    float x0 = i * 0.25f;
                    sw.GetComponent<RectTransform>().Place(new Vector2(x0, 0f), new Vector2(x0, 1f), new Vector2(6f, 0f), new Vector2(46f, 0f));
                }
            }
            RectTransform ChoiceRow(string title)
            {
                UiKit.Label(Row(20f), title, 15, UiKit.Muted, TextAnchor.LowerLeft, FontStyle.Bold);
                return Row(42f);
            }
            Button Choice(RectTransform r, int i, string label, UnityEngine.Events.UnityAction a)
            {
                var b = UiKit.Btn(r, label, label, 14, UiKit.ButtonBg, UiKit.Ink, a);
                b.GetComponent<RectTransform>().Place(new Vector2(i * 0.25f, 0f), new Vector2((i + 1) * 0.25f, 1f), new Vector2(2f, 0f), new Vector2(-2f, 0f));
                return b;
            }
            var texRow = ChoiceRow("Skin texture");
            string[] texNames = { "Smooth", "Normal", "Polygon", "More\npolygon" };
            BodyTexture[] texValues = { BodyTexture.Smooth, BodyTexture.Normal, BodyTexture.Polygon, BodyTexture.MorePolygon };
            for (int i = 0; i < 4; i++)
            {
                var v = texValues[i];
                textureButtons.Add((Choice(texRow, i, texNames[i], () => SetTexture(v)), v));
            }
            var shapeRow = ChoiceRow("Body shape");
            FishShape[] shapes = { FishShape.Normal, FishShape.Eel, FishShape.Round, FishShape.Flat };
            string[] shapeNames = { "Normal", "Long", "Round", "Flat" };
            for (int i = 0; i < 4; i++)
            {
                var v = shapes[i];
                shapeButtons.Add((Choice(shapeRow, i, shapeNames[i], () => SetShape(v)), v));
            }

            var info = UiKit.Box(root, "Info", UiKit.Panel, UiKit.Round);
            info.raycastTarget = false;
            info.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-340f, 16f), new Vector2(340f, 104f));
            infoText = UiKit.Label(info.transform, Help, 17, UiKit.Ink, TextAnchor.MiddleCenter);
            infoText.rectTransform.Fill(14f);
        }

        public const float TileW = 86f, TileH = 86f, TileGap = 6f;
        /// Where the tiles start under the folder tabs.
        const float TilesTop = 104f;
        /// How many parts a folder can show: 3 across, 7 down.
        public const int FolderRoom = 21;

        Tile MakeTile(RectTransform parent, CreaturePartDef def)
        {
            var bg = UiKit.Box(parent, def.name, UiKit.ButtonBg, UiKit.Round);
            var rt = bg.rectTransform;
            var picFrame = UiKit.Box(rt, "picture", UiKit.Well, UiKit.Round).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(5f, -60f), new Vector2(-5f, -5f));
            var tex = game != null ? game.Icon(def.id) : null;
            if (tex != null)
            {
                var pic = UiKit.Rect("image", picFrame).Fill(3f).gameObject.AddComponent<RawImage>();
                pic.texture = tex;
                pic.raycastTarget = false;
            }
            else
                UiKit.Box(picFrame, "dot", def.color, UiKit.Circle).rectTransform
                    .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-20f, -20f), new Vector2(20f, 20f));
            var cost = UiKit.Box(picFrame, "cost", UiKit.Accent, UiKit.Circle).rectTransform
                .Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 1f), new Vector2(-1f, 24f));
            UiKit.Label(cost, def.cost.ToString(), 12, UiKit.AccentInk, TextAnchor.MiddleCenter, FontStyle.Bold);
            var padlock = UiKit.Box(picFrame, "Padlock", Color.white, FishHud.PadlockSprite());
            padlock.raycastTarget = false;
            padlock.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-17f, -19f), new Vector2(17f, 19f));
            UiKit.Label(rt, def.name, 12, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform
                .Place(Vector2.zero, new Vector2(1f, 0f), new Vector2(2f, 1f), new Vector2(-2f, 24f));

            var d = def;
            var trigger = bg.gameObject.AddComponent<EventTrigger>();
            AddTrigger(trigger, EventTriggerType.PointerDown, () => Pick(d, true));
            AddTrigger(trigger, EventTriggerType.PointerEnter, () => { if (held == null) infoText.text = Unlocked(d) ? d.name + " (" + d.cost + " DNA): " + d.description : d.name + ": " + Locked; });
            AddTrigger(trigger, EventTriggerType.PointerExit, () => { if (held == null) infoText.text = Help; });
            return new Tile { def = def, go = bg.gameObject, bg = bg, padlock = padlock };
        }

        /// Opens a folder of parts on the left (the others' parts are hidden).
        public void OpenFolder(int f)
        {
            folder = Mathf.Clamp(f, 0, Folders.Length - 1);
            int n = 0;
            foreach (var t in tiles)
            {
                bool show = FolderOf(t.def) == folder && (!t.def.devOnly || MakerMode) && n < FolderRoom;
                t.go.SetActive(show);
                if (!show) continue;
                float x0 = 12f + (n % 3) * (TileW + TileGap), y0 = -TilesTop - (n / 3) * (TileH + TileGap);
                t.bg.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x0, y0 - TileH), new Vector2(x0 + TileW, y0));
                n++;
            }
            for (int i = 0; i < folderTabs.Count; i++) Lit(folderTabs[i].button, i == folder);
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
            float bottom = TilesTop + rows * (TileH + TileGap) - TileGap + 8f;
            float screen = canvas.GetComponent<CanvasScaler>().referenceResolution.y;
            return (bottom, screen - 112f - 16f);
        }

        static void AddTrigger(EventTrigger trigger, EventTriggerType type, System.Action action)
        {
            var e = new EventTrigger.Entry { eventID = type };
            e.callback.AddListener(_ => action());
            trigger.triggers.Add(e);
        }

        static void Lit(Button b, bool on)
        {
            b.GetComponent<Image>().color = on ? UiKit.Accent : UiKit.ButtonBg;
            b.GetComponentInChildren<Text>().color = on ? UiKit.AccentInk : UiKit.Ink;
        }

        // ---------- Open / close ----------

        float savedFogStart, savedFogEnd;

        /// Opens the editor on the player's creature. newCreature: the first time, straight after the fish stage.
        public void Open(CreatureDesign design, int dna, IEnumerable<string> found, bool newCreature = false)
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
            open = true;
            stage.gameObject.SetActive(true);
            Rebuild();
            nameField.gameObject.SetActive(true);
            nameField.SetTextWithoutNotify(working.name);
            newHint.gameObject.SetActive(newCreature);
            doneBtn.GetComponentInChildren<Text>().text = MakerMode ? "Done" : "Walk!";
            dnaBox.gameObject.SetActive(!MakerMode);
            kindBox.gameObject.SetActive(MakerMode);
            canvas.enabled = true;
            savedFogStart = RenderSettings.fogStartDistance;
            savedFogEnd = RenderSettings.fogEndDistance;
            RenderSettings.fogStartDistance = 400f;
            RenderSettings.fogEndDistance = 900f;
            OpenFolder(folder);
            PlaceCamera();
            Refresh();
        }

        /// Opens the editor on one of the wild species (every part, no DNA). Done hands the edited species back.
        public void OpenForMaker(SpeciesEntry e, System.Action<SpeciesEntry> done)
        {
            entry = e.Clone();
            makerDone = done;
            var all = new List<string>();
            foreach (var p in CreaturePartCatalog.All) all.Add(p.id);
            Open(entry.design, 99999, all);
        }

        public void Close()
        {
            if (!MakerMode && CreatureStats.From(working).diet == Diet.None)
            {
                DropHeld();
                warnUntil = Time.unscaledTime + 4f;
                infoText.text = NoMouth;
                infoText.color = WarnRed;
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
            var look = StagePos + Vector3.up * body.Height * 0.5f;
            cam.transform.SetPositionAndRotation(look - rot * Vector3.forward * dist, rot);
            if (working != null) PlaceHandles(-1, default, null);
        }

        // ---------- Changing the creature ----------

        void Rebuild()
        {
            body.Build(working);
            RebuildHandles();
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

        void SetColor(Color c)
        {
            working.bodyColor = new Color(c.r, c.g, c.b, 1f);
            Rebuild();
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
            var legColor = new Color(working.bodyColor.r * 0.88f, working.bodyColor.g * 0.88f, working.bodyColor.b * 0.88f, 1f);
            GameObject go;
            if (def.group == CreaturePartGroup.Feet) go = CreaturePartFactory.Foot(def.id, stage, legColor, 1.3f * body.PartSize);
            else if (def.group == CreaturePartGroup.Legs) go = CreaturePartFactory.LegModel(stage, legColor);
            else
            {
                go = CreaturePartFactory.Build(def, stage, mirrored, working.bodyColor);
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
            bool ok = h.def.group == CreaturePartGroup.Legs ? AddLegs(along, around) : PlacePart(h.def, along, around, h.scale);
            if (!ok && infoText.text == Help) infoText.text = "Not enough DNA for that.";
        }

        /// Puts a part on (its mirror twin too, when Mirror is on and it's off the middle line). A new mouth replaces the old one.
        public bool PlacePart(CreaturePartDef def, float along, float around, float scale = 1f)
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
            if (twin) working.AddPair(def.id, along, around, scale);
            else working.Add(def.id, along, around, scale);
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
        public void Bend(int i, float by)
        {
            if (i < 0 || i >= working.sections.Count) return;
            var s = working.sections[i];
            s.rise = Mathf.Clamp(s.rise + by, -MaxRise, MaxRise);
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
            float step = 0.01f, prev = 0f;
            for (float d = 0f; d < 40f; d += step)
            {
                if (body.Inside(o + dir * d) > 0f) { prev = d; continue; }
                float lo = prev, hi = d;
                for (int k = 0; k < 10; k++) { float m = (lo + hi) * 0.5f; if (body.Inside(o + dir * m) <= 0f) hi = m; else lo = m; }
                var p = o + dir * hi;
                along = Mathf.Clamp01(Mathf.InverseLerp(body.TailZ, body.HeadZ, p.z));
                around = Mathf.Atan2(p.x, p.y - body.Skin.RiseAt(p.z)) * Mathf.Rad2Deg;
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
            while (legHandles.Count < need) legHandles.Add((Handle(stage, "leg handle", false), default));
            int k = 0;
            foreach (var l in working.legs)
            {
                if (l.Left) continue;
                for (int j = 0; j < 3; j++) { legHandles[k] = (legHandles[k].t, new LegHandle { uid = l.uid, joint = j }); k++; }
            }
            for (int i = 0; i < legHandles.Count; i++) legHandles[i].t.gameObject.SetActive(i < need);
            for (int i = need; i < legHandles.Count; i++) legHandles[i] = (legHandles[i].t, default);
            PlaceHandles(-1, default, null);
        }

        /// Where section i's dot sits: on the skin, on the side facing the camera (so it looks like it's in the body).
        public Vector3 DotWorld(int i)
        {
            var skin = body.Skin.transform;
            float z = body.Skin.SectionZ(i);
            var centre = new Vector3(0f, working.sections[i].rise, z);
            var toCam = skin.InverseTransformPoint(game.cam.Cam.transform.position) - centre;
            var flat = new Vector2(toCam.x, toCam.y);
            if (flat.sqrMagnitude < 1e-6f) flat = Vector2.up;
            flat.Normalize();
            var r = body.Skin.RadiiAt(z);
            float ry = flat.y < 0f ? r.y * 0.88f : r.y;
            float t = 1f / Mathf.Sqrt((flat.x * flat.x) / (r.x * r.x) + (flat.y * flat.y) / (ry * ry));
            return skin.TransformPoint(centre + new Vector3(flat.x, flat.y, 0f) * t * 0.98f);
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
            var leg = VisibleLeg(h.uid);
            var (hip, knee, foot) = body.LegJoints(leg != null ? leg.uid : h.uid);
            return h.joint == 0 ? hip : h.joint == 1 ? knee : foot;
        }

        /// Places every handle. Spine dots show only near the cursor (mouse: the cursor's screen spot, or null for none).
        void PlaceHandles(int hot, LegHandle hotLeg, Vector2? mouse)
        {
            var white = new Color(1f, 1f, 1f, 0.95f);
            var cam = game.cam.Cam;
            for (int i = 0; i < working.sections.Count; i++)
            {
                var w = DotWorld(i);
                dots[i].position = w;
                bool near = hot == i;
                if (!near && mouse.HasValue)
                {
                    var s = cam.WorldToScreenPoint(w);
                    near = s.z > 0f && Vector2.Distance(mouse.Value, s) < DotShowPixels * Mathf.Max(0.6f, Screen.height / 1080f);
                }
                dots[i].gameObject.SetActive(near);
                dots[i].localScale = Vector3.one * (hot == i ? 0.1f : 0.07f);
                Tint(dots[i], hot == i ? UiKit.Accent : white);
            }
            var t = body.Skin.transform;
            headArrow.position = t.TransformPoint(new Vector3(0f, working.sections[0].rise, body.HeadZ + 0.55f));
            headArrow.rotation = t.rotation;
            tailArrow.position = t.TransformPoint(new Vector3(0f, working.sections[working.sections.Count - 1].rise, body.TailZ - 0.75f));
            tailArrow.rotation = t.rotation * Quaternion.Euler(0f, 180f, 0f);
            Tint(headArrow, hot == 100 ? UiKit.Accent : white);
            Tint(tailArrow, hot == 101 ? UiKit.Accent : white);
            foreach (var (tr, h) in legHandles)
            {
                if (!h.Valid) continue;
                bool isHot = hotLeg.uid == h.uid && hotLeg.joint == h.joint;
                tr.position = LegHandleWorld(h);
                tr.localScale = Vector3.one * (isHot ? 0.13f : 0.1f);
                Tint(tr, isHot ? UiKit.Accent : h.joint == 0 ? HipColor : h.joint == 1 ? KneeColor : FootColor);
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
            return best;
        }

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
            var w = id == 100 ? headArrow.position : id == 101 ? tailArrow.position : DotWorld(id);
            return game.cam.Cam.WorldToScreenPoint(w);
        }

        public Vector2 LegHandleScreen(int uid, int joint) => game.cam.Cam.WorldToScreenPoint(LegHandleWorld(new LegHandle { uid = uid, joint = joint }));

        // ---------- Info ----------

        public void Refresh()
        {
            if (working == null) return;
            dnaText.text = budget.ToString();
            mirrorLabel.text = mirror ? "Mirror on" : "Mirror off";
            testLabel.text = testWalk ? "Stop walk" : "Test walk";
            foreach (var (b, v) in textureButtons) Lit(b, working.bodyTexture == v);
            foreach (var (b, v) in shapeButtons) Lit(b, working.shape == v);
            foreach (var (k, bg, label) in kindButtons)
            {
                bool on = entry != null && entry.kind == k;
                bg.color = on ? UiKit.Accent : UiKit.ButtonBg;
                label.color = on ? UiKit.AccentInk : UiKit.Ink;
            }
            foreach (var t in tiles)
            {
                bool have = Unlocked(t.def);
                t.padlock.gameObject.SetActive(!have);
                t.bg.color = !have ? new Color(UiKit.ButtonBg.r * 0.7f, UiKit.ButtonBg.g * 0.7f, UiKit.ButtonBg.b * 0.7f, 1f)
                    : Cost(t.def) <= budget ? UiKit.ButtonBg : TooDear;
            }
            var s = CreatureStats.From(working);
            dietText.text = s.diet switch
            {
                Diet.Herbivore => "Eats fruit and berries",
                Diet.Carnivore => "Eats meat",
                Diet.Omnivore => "Eats fruit, berries and meat",
                _ => "Needs a mouth to eat",
            };
            dietText.color = s.diet == Diet.None ? WarnRed : UiKit.Ink;
            string legs = s.legPairs == 0 ? "No legs: it slithers (slow)" : s.legPairs + (s.legPairs == 1 ? " pair of legs" : " pairs of legs");
            if (s.grab) legs += ", arms";
            if (s.sight <= 0f) legs += ".  Blind: add an eye";
            legsText.text = legs;
            legsText.color = s.sight > 0f && s.legPairs > 0 ? UiKit.Muted : WarnRed;
            bool blocked = !MakerMode && s.diet == Diet.None;
            doneBtn.GetComponent<Image>().color = blocked ? UiKit.ButtonBg : UiKit.Accent;
            doneBtn.GetComponentInChildren<Text>().color = blocked ? UiKit.Muted : UiKit.AccentInk;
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
                UiKit.SetMeter(fill, v / max, 2f);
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
            body.Tick(Time.deltaTime, 2.5f);
            body.Animate(Time.time);

            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) DropHeld();

            if (held != null) StepHeld(mouse, ray, overUi, onBody, along, around);
            else if (DraggingBody) StepBodyDrag(mouse, ray);
            else if (dragLeg.Valid) StepLegDrag(mouse, ray, onBody, along, around);
            else if (dragHandle >= 0) StepSpineDrag(mouse, mp, ray, cam);
            else StepHover(mouse, mp, ray, overUi, onBody);

            bool warn = Time.unscaledTime < warnUntil;
            if (warn) infoText.text = NoMouth;
            infoText.color = warn ? WarnRed : UiKit.Ink;

            if (!mouse.leftButton.isPressed) orbiting = false;
            if (orbiting)
            {
                var d = mouse.delta.ReadValue();
                yaw += d.x * 0.3f;
                pitch = Mathf.Clamp(pitch - d.y * 0.2f, -10f, 60f);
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
            infoText.text = "Body height " + body.Lift.ToString("0.00") + " m (" + min.ToString("0.0") + " to " + max.ToString("0.0") + "). The feet stay on the ground: higher means longer legs, which run faster and jump higher.";
            if (!mouse.leftButton.isPressed) { DraggingBody = false; PlaceCamera(); }
            PlaceHandles(-1, default, null);
        }

        void StepLegDrag(Mouse mouse, Ray ray, bool onBody, float along, float around)
        {
            if (dragLeg.joint == 0)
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
                    : l.planted ? "Foot: on the ground. Drag it up to lift it. To make the legs longer, drag the body up."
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
                // A dot: the spine follows the cursor up or down there.
                var by = body.Skin.transform.InverseTransformVector(PlaneDelta(ray));
                if (Mathf.Abs(by.y) > 1e-5f) Bend(dragHandle, by.y);
                infoText.text = "Drag up or down to bend the spine. Scroll on a dot to make the body thicker or thinner there.";
            }
            else
            {
                var t = body.Skin.transform;
                var end = dragHandle == 100 ? headArrow.position : tailArrow.position;
                var outward = dragHandle == 100 ? t.forward : -t.forward;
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
            if (!mouse.leftButton.isPressed) dragHandle = -1;
            PlaceHandles(dragHandle, default, mp);
        }

        /// Starts dragging a leg's handle: knees and feet move in a flat plane facing the camera.
        public void BeginLegDrag(LegHandle h)
        {
            dragLeg = h;
            BeginPlaneDrag(LegJointWorld(h));
        }

        /// Starts bending the spine at a dot (or stretching it, at an arrow).
        public void BeginSpineDrag(int i)
        {
            dragHandle = i;
            dragStretch = 0f;
            if (i < 100) BeginPlaneDrag(DotWorld(i));
        }

        void StepHover(Mouse mouse, Vector2 mp, Ray ray, bool overUi, bool onBody)
        {
            bool free = !overUi && !orbiting;
            var legH = free ? LegHandleAt(mp) : default;
            int handle = free && !legH.Valid ? HandleAt(mp) : -1;
            var leg = free && !legH.Valid && handle < 0 ? LegUnder(ray) : null;
            var hover = free && !legH.Valid && handle < 0 && leg == null ? PartUnder(ray) : null;
            PlaceHandles(handle, legH, free ? mp : (Vector2?)null);
            float scroll = mouse.scroll.ReadValue().y;
            if (legH.Valid)
            {
                infoText.text = legH.joint == 0 ? "Hip: drag it over the body to move this pair of legs."
                    : legH.joint == 1 ? "Knee: drag it to bend the leg." : "Foot: drag it up to lift it off the ground, or about to place it.";
                if (mouse.leftButton.wasPressedThisFrame) BeginLegDrag(legH);
            }
            else if (handle >= 0)
            {
                infoText.text = handle >= 100 ? "Drag the arrow to make your creature longer or shorter."
                    : "Scroll to make the body thicker or thinner here. Drag to bend the spine.";
                if (handle < 100 && Mathf.Abs(scroll) > 0.01f) Fatten(handle, scroll > 0 ? 0.03f : -0.03f);
                if (mouse.leftButton.wasPressedThisFrame) BeginSpineDrag(handle);
            }
            else if (leg != null)
            {
                var foot = CreaturePartCatalog.Get(leg.footId);
                infoText.text = "Legs with " + (foot != null ? foot.name.ToLower() : "plain foot") + ". Scroll to make them thicker or thinner, right-click to remove them. Drag a foot from the Legs folder onto them to change it.";
                if (Mathf.Abs(scroll) > 0.01f) Thicken(leg, scroll > 0 ? 0.1f : -0.1f);
                if (mouse.rightButton.wasPressedThisFrame) RemoveLegs(leg);
                else if (mouse.leftButton.wasPressedThisFrame) orbiting = true;
            }
            else if (hover != null)
            {
                var def = CreaturePartCatalog.Get(hover.id);
                infoText.text = def.name + ": " + def.description + "  Drag to move, right-click to remove, scroll to resize.";
                if (Mathf.Abs(scroll) > 0.01f) Resize(hover, scroll > 0 ? 0.1f : -0.1f);
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    float scale = hover.scale;
                    RemovePart(hover);
                    Pick(def, true);
                    if (held != null) held.scale = scale;
                }
                else if (mouse.rightButton.wasPressedThisFrame) RemovePart(hover);
            }
            else if (onBody)
            {
                infoText.text = "Drag the body up or down to make your creature stand taller or lower.";
                if (mouse.leftButton.wasPressedThisFrame && HitBody(ray, out float a, out float r))
                    BeginBodyDrag(body.Torso.TransformPoint(body.Surface(a, r, out _)));
            }
            else
            {
                if (free && Time.unscaledTime > warnUntil) infoText.text = Help;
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

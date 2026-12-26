using System.Collections.Generic;
using Spork.Cell;
using Spork.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The cell editor, laid out like a creature editor: part pictures on the left (one list, thin lines between groups), the cell floating in
    /// the middle over blurry water, name and DNA along the top, stats and colours on the right.
    /// Drag a part picture onto the cell and let go (letting go anywhere else puts it back). With Mirror on, a twin goes on the
    /// other side. Click a placed part to move it, drop it off the cell (or right-click it) to remove it and get its
    /// DNA back, scroll over it to resize it. Drag empty space to turn the view.
    public class CellEditor : MonoBehaviour
    {
        public static readonly Vector3 StagePos = new Vector3(0f, 0f, -500f);
        const int MaxParts = 30;

        static readonly Color[] Swatches =
        {
            new Color(0.45f, 0.86f, 0.74f), new Color(0.45f, 0.76f, 0.96f), new Color(0.66f, 0.9f, 0.42f), new Color(1f, 0.62f, 0.74f),
            new Color(1f, 0.6f, 0.45f), new Color(0.72f, 0.6f, 0.98f), new Color(1f, 0.85f, 0.42f), new Color(0.9f, 0.95f, 0.95f),
        };

        static readonly PartGroup[] Groups = { PartGroup.Mouth, PartGroup.Movement, PartGroup.Defence, PartGroup.Sense };

        class Held
        {
            public PartDef def;
            public float scale = 1f;
            public bool moving;
            public bool dragging;
            public int paidCount;
            public List<PlacedPart> originals = new List<PlacedPart>();
        }


        class Tile
        {
            public PartDef def;
            public GameObject go;
            public CanvasGroup group;
            public Image bg, frame;
            public GameObject cost, locked;
            public Graphic picture;
            public Color pictureColor;
        }

        /// Locked parts can't be used in the player's editor. The creature maker offers every part.
        bool Locked(PartDef def) => !CreatureMode && !game.IsUnlocked(def.id);

        // A part you can't afford turns bright red.
        static readonly Color TooDear = new Color(0.95f, 0.16f, 0.2f, 1f), TooDearFrame = new Color(0.5f, 0.05f, 0.09f, 1f);

        CellStageGame game;
        CellBody body;
        Decor backdrop;
        Canvas canvas;
        CellDesign working;
        int budget;
        bool open, mirror = true, orbiting;
        float yaw;
        int hoverUid;
        Held held;
        /// True while a part is being dragged.
        public bool Holding => held != null;
        Transform ghostA, ghostB;

        Text dnaText, infoText, dietText, sightText;
        InputField nameField;
        Button mirrorBtn, doneBtn;
        /// The body texture and body type buttons, with the choice each one makes.
        public readonly List<(Button button, BodyTexture value)> textureButtons = new List<(Button, BodyTexture)>();
        public readonly List<(Button button, BodyType value)> typeButtons = new List<(Button, BodyType)>();
        float warnUntil;
        /// The hint for a locked part, shown at the bottom for a few seconds after clicking one.
        public const string LockedHint = "This part is locked. Kill creatures that have it to unlock it.";
        public const float LockedHintTime = 3.5f;
        float lockedHintUntil = -99f;

        // Creature mode (the designer's creature maker): DNA is free and the top-left box picks the size.
        CreatureEntry creature;
        System.Action<CreatureEntry> creatureDone;
        RectTransform dnaBox, sizeBox, frontTag, backTag;
        /// Which tag hides because its spine arrow is under the cursor (0 Front, 1 Back, -1 neither), so the arrow isn't covered.
        int hideTag = -1;
        readonly List<(CreatureSize size, Image bg, Text label)> sizeButtons = new List<(CreatureSize, Image, Text)>();
        public bool CreatureMode => creatureDone != null;
        /// True while the editor is the new-game screen, where the player names and builds their first cell.
        public bool NewGame { get; private set; }
        Text newGameHint;
        Button diceBtn;

        // Random names are built from these: a start sound and a vowel sound per syllable, then maybe an ending.
        static readonly string[] NameStarts = { "b", "bl", "br", "d", "dr", "f", "fl", "g", "gl", "gr", "k", "kl", "m", "n", "p", "pl", "s", "sk", "sn", "sp", "t", "tr", "v", "w", "z", "zw", "sh", "ch", "qu", "" };
        static readonly string[] NameVowels = { "a", "e", "i", "o", "u", "oo", "ee", "ai", "ou", "y" };
        static readonly string[] NameEnds = { "", "", "", "b", "m", "n", "p", "x", "rk", "sh", "ble", "bby", "ggle", "rp", "sk", "zle" };

        /// A made-up name with at least two vowels in it (a, e, i, o, u), like "Blorbi" or "Snoogle".
        public static string RandomName()
        {
            while (true)
            {
                var sb = new System.Text.StringBuilder();
                int syllables = Random.Range(1, 4);
                for (int i = 0; i < syllables; i++)
                    sb.Append(NameStarts[Random.Range(0, NameStarts.Length)]).Append(NameVowels[Random.Range(0, NameVowels.Length)]);
                sb.Append(NameEnds[Random.Range(0, NameEnds.Length)]);
                var name = sb.ToString();
                if (name.Length < 3 || name.Length > 11 || VowelCount(name) < 2) continue;
                return char.ToUpperInvariant(name[0]) + name.Substring(1);
            }
        }

        public static int VowelCount(string s)
        {
            int n = 0;
            foreach (char c in s.ToLowerInvariant())
                if ("aeiou".IndexOf(c) >= 0) n++;
            return n;
        }

        void RollName()
        {
            if (working == null) return;
            string name;
            do name = RandomName(); while (name == working.name);
            working.name = name;
            nameField.SetTextWithoutNotify(name);
        }
        const string NoMouth = "Your cell needs a mouth to eat. Add a Sieve mouth, Snapper jaw or Siphon before you finish.";
        static readonly Color WarnRed = new Color(1f, 0.42f, 0.4f, 1f);
        Text mirrorLabel;
        // The spine: dots down the middle of the cell, an arrow at each end to stretch it.
        Transform spine;
        readonly List<Renderer> spineDots = new List<Renderer>();
        readonly Renderer[] spineArrows = new Renderer[2];
        int spineDrag = -1; // which arrow is being dragged: 0 front, 1 back
        readonly List<Tile> tiles = new List<Tile>();
        readonly List<(string stat, RectTransform fill, Text value)> meters = new List<(string, RectTransform, Text)>();

        const string Help = "Drag a part onto your cell. Click a part to move it, right-click to remove it, scroll over it to resize it. Hover the middle of the cell to see its spine. Drag empty space to turn the view, scroll it to zoom.";

        public bool IsOpen => open;
        public Canvas Canvas => canvas;
        public CellBody Body => body;

        public void Init(CellStageGame g)
        {
            game = g;

            var stage = new GameObject("Editor stage").transform;
            stage.position = StagePos;

            // A soft pool of light under the cell, and blurry shapes drifting far below.
            var glowPool = new GameObject("light pool");
            glowPool.transform.SetParent(stage, false);
            glowPool.transform.localPosition = new Vector3(0f, -2.5f, 0f);
            glowPool.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            glowPool.transform.localScale = Vector3.one * 9f;
            glowPool.AddComponent<MeshFilter>().sharedMesh = FoodSpawner.Quad;
            var gr = glowPool.AddComponent<MeshRenderer>();
            gr.sharedMaterial = game.blobMaterial;
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", new Color(0.75f, 0.95f, 0.95f, 0.45f));
            mpb.SetFloat("_Softness", 1f);
            mpb.SetFloat("_Wobble", 0.3f);
            gr.SetPropertyBlock(mpb);

            backdrop = new GameObject("Editor ocean").AddComponent<Decor>();
            backdrop.transform.SetParent(stage, false);
            backdrop.transform.localPosition = Vector3.zero;
            backdrop.Build(game.blobMaterial, game.glowMaterial, stage, 22f, 26, 140, 9);

            var cell = new GameObject("Editor cell");
            cell.transform.SetParent(stage, false);
            body = cell.AddComponent<CellBody>();
            body.hitboxes = true;
            BuildSpine(stage);

            canvas = UiKit.MakeCanvas(gameObject, 20);
            BuildUi(canvas.transform);
            canvas.enabled = false;
        }

        // ---------- UI ----------

        void BuildUi(Transform root)
        {
            // Front and Back tags float just ahead of and behind the cell, so it's clear which way it will swim.
            // Made first so they sit under the panels.
            frontTag = DirectionTag(root, "Front", UiKit.Accent, UiKit.AccentInk);
            backTag = DirectionTag(root, "Back", new Color(0.04f, 0.17f, 0.19f, 0.85f), new Color(0.93f, 0.99f, 0.97f, 0.9f));
            // Top left: DNA
            dnaBox = UiKit.Box(root, "DNA", UiKit.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -100f), new Vector2(316f, -12f));

            // Same spot, creature mode only: Small / Normal / Big
            sizeBox = UiKit.Box(root, "Size", UiKit.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -100f), new Vector2(316f, -12f));
            UiKit.Label(sizeBox, "Creature size", 15, UiKit.Muted, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform
                .Place(Vector2.zero, Vector2.one, new Vector2(20f, 0f), new Vector2(-16f, -10f));
            var sizes = new[] { CreatureSize.Small, CreatureSize.Normal, CreatureSize.Big };
            for (int i = 0; i < sizes.Length; i++)
            {
                var sz = sizes[i];
                float x0 = i / 3f, x1 = (i + 1) / 3f;
                var b = UiKit.Btn(sizeBox, sz.ToString(), sz.ToString(), 17, UiKit.ButtonBg, UiKit.Ink, () => SetSize(sz));
                b.GetComponent<RectTransform>().Place(new Vector2(x0, 0f), new Vector2(x1, 0f), new Vector2(i == 0 ? 14f : 4f, 12f), new Vector2(i == 2 ? -14f : -4f, 52f));
                sizeButtons.Add((sz, b.GetComponent<Image>(), b.GetComponentInChildren<Text>()));
            }
            sizeBox.gameObject.SetActive(false);
            UiKit.Label(dnaBox, "DNA to spend", 15, UiKit.Muted, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform
                .Place(Vector2.zero, Vector2.one, new Vector2(20f, 0f), new Vector2(-16f, -12f));
            dnaText = UiKit.Label(dnaBox, "0", 40, UiKit.Accent, TextAnchor.LowerLeft, FontStyle.Bold);
            dnaText.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(20f, 6f), new Vector2(-16f, 0f));

            // Top centre: the cell's name
            var nameBox = UiKit.Rect("Name", root).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-170f, -84f), new Vector2(170f, -24f));
            nameField = MakeInput(nameBox, 30);
            nameField.onValueChanged.AddListener(v => { if (working != null) working.name = v; });

            // Left of the name: a die that rolls a random name.
            diceBtn = UiKit.Btn(root, "Random name", "", 12, new Color(0.96f, 0.97f, 0.93f), UiKit.Ink, RollName);
            var die = diceBtn.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-232f, -80f), new Vector2(-180f, -28f));
            foreach (var (px, py) in new[] { (0.27f, 0.27f), (0.73f, 0.27f), (0.5f, 0.5f), (0.27f, 0.73f), (0.73f, 0.73f) })
            {
                var pip = UiKit.Box(die, "pip", new Color(0.08f, 0.2f, 0.22f), UiKit.Circle);
                pip.raycastTarget = false;
                pip.rectTransform.Place(new Vector2(px, py), new Vector2(px, py), new Vector2(-5f, -5f), new Vector2(5f, 5f));
            }
            var diceHover = diceBtn.gameObject.AddComponent<EventTrigger>();
            AddTrigger(diceHover, EventTriggerType.PointerEnter, () => { if (held == null) infoText.text = "Roll a random name."; });
            AddTrigger(diceHover, EventTriggerType.PointerExit, () => { if (held == null) infoText.text = Help; });

            newGameHint = UiKit.Label(root, "Make your cell: name it, give it parts, then press Swim!", 19, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            newGameHint.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-330f, -124f), new Vector2(330f, -92f));
            newGameHint.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.6f);
            newGameHint.gameObject.SetActive(false);

            // Top right: mirror, done
            float x = -16f;
            Button TopBtn(string name, string label, float w, Color bg, Color fg, UnityEngine.Events.UnityAction a, int size = 19)
            {
                var b = UiKit.Btn(root, name, label, size, bg, fg, a);
                b.GetComponent<RectTransform>().Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(x - w, -88f), new Vector2(x, -24f));
                x -= w + 10f;
                return b;
            }
            doneBtn = TopBtn("Done", "Done", 132f, UiKit.Accent, UiKit.AccentInk, Close, 24);
            mirrorBtn = TopBtn("Mirror", "Mirror on", 132f, UiKit.Panel, UiKit.Ink, ToggleMirror);
            mirrorLabel = mirrorBtn.GetComponentInChildren<Text>();

            // Left: every part as a picture tile, one list, with a thin line between mouths, movement, defence and senses
            var left = UiKit.Box(root, "Parts", UiKit.Panel, UiKit.Round).rectTransform
                .Place(Vector2.zero, new Vector2(0f, 1f), new Vector2(16f, 16f), new Vector2(316f, -112f));
            float y = -12f;
            for (int gi = 0; gi < Groups.Length; gi++)
            {
                int n = 0;
                foreach (var def in PartCatalog.All)
                {
                    if (def.group != Groups[gi]) continue;
                    tiles.Add(MakeTile(left, def, 12f + (n % 3) * (TileW + TileGap), y - (n / 3) * (TileH + TileGap)));
                    n++;
                }
                y -= Mathf.CeilToInt(n / 3f) * (TileH + TileGap);
                if (gi < Groups.Length - 1)
                {
                    y -= 4f;
                    UiKit.Box(left, "divider", new Color(UiKit.Muted.r, UiKit.Muted.g, UiKit.Muted.b, 0.35f)).rectTransform
                        .Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, y - 1f), new Vector2(-16f, y + 1f));
                    y -= 12f;
                }
            }

            // Right: what the cell can do, and its colour
            var right = UiKit.Box(root, "Cell", UiKit.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(1f, 0f), Vector2.one, new Vector2(-316f, 16f), new Vector2(-16f, -112f));
            float ry = -16f;
            RectTransform Row(float h)
            {
                var r = UiKit.Rect("row", right).Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(18f, ry - h), new Vector2(-18f, ry));
                ry -= h + 8f;
                return r;
            }

            dietText = UiKit.Label(Row(28f), "", 20, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            sightText = UiKit.Label(Row(24f), "", 16, UiKit.Muted, TextAnchor.MiddleLeft, FontStyle.Bold);

            foreach (var stat in new[] { "Speed", "Turning", "Bite", "Dash", "Defence", "Sight" })
            {
                var r = Row(36f);
                UiKit.Label(r, stat, 16, UiKit.Muted, TextAnchor.UpperLeft).rectTransform.Place(Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var val = UiKit.Label(r, "", 16, UiKit.Ink, TextAnchor.UpperRight, FontStyle.Bold);
                var fill = UiKit.Meter(r, UiKit.FillColor, out _);
                fill.parent.GetComponent<RectTransform>().Place(Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 14f));
                meters.Add((stat, fill, val));
            }


            ry -= 6f;
            UiKit.Label(Row(22f), "Body colour", 16, UiKit.Muted, TextAnchor.LowerLeft, FontStyle.Bold);
            for (int row = 0; row < 2; row++)
            {
                var r = Row(44f);
                for (int i = 0; i < 4; i++)
                {
                    var c = Swatches[row * 4 + i];
                    var sw = UiKit.Btn(r, "swatch", "", 10, c, Color.clear, () => SetColor(c), UiKit.Circle);
                    float x0 = i * 0.25f;
                    sw.GetComponent<RectTransform>().Place(new Vector2(x0, 0f), new Vector2(x0, 1f), new Vector2(6f, 0f), new Vector2(50f, 0f));
                }
            }

            // The skin (how faceted it is) and the body's shape: four buttons each, the chosen one lit up.
            RectTransform ChoiceRow(string title)
            {
                ry -= 4f;
                UiKit.Label(Row(22f), title, 16, UiKit.Muted, TextAnchor.LowerLeft, FontStyle.Bold);
                return Row(46f);
            }
            Button Choice(RectTransform r, int i, string label, UnityEngine.Events.UnityAction a)
            {
                var b = UiKit.Btn(r, label, label, 14, UiKit.ButtonBg, UiKit.Ink, a);
                b.GetComponent<RectTransform>().Place(new Vector2(i * 0.25f, 0f), new Vector2((i + 1) * 0.25f, 1f), new Vector2(2f, 0f), new Vector2(-2f, 0f));
                return b;
            }
            var texRow = ChoiceRow("Body texture");
            string[] texNames = { "Smooth", "Normal", "Polygon", "More\npolygon" };
            BodyTexture[] texValues = { BodyTexture.Smooth, BodyTexture.Normal, BodyTexture.Polygon, BodyTexture.MorePolygon };
            for (int i = 0; i < 4; i++)
            {
                var v = texValues[i];
                textureButtons.Add((Choice(texRow, i, texNames[i], () => SetTexture(v)), v));
            }
            var typeRow = ChoiceRow("Body type");
            // (The U shape is no longer offered; an old U-shaped cell opens as a normal one.)
            string[] typeNames = { "Normal", "Sideways", "Noodle" };
            BodyType[] typeValues = { BodyType.Normal, BodyType.Sideways, BodyType.Noodle };
            for (int i = 0; i < 3; i++)
            {
                var v = typeValues[i];
                var b = Choice(typeRow, i, typeNames[i], () => SetBodyType(v));
                b.GetComponent<RectTransform>().Place(new Vector2(i / 3f, 0f), new Vector2((i + 1) / 3f, 1f), new Vector2(2f, 0f), new Vector2(-2f, 0f));
                typeButtons.Add((b, v));
            }

            // Bottom: help, or the part under the cursor
            var info = UiKit.Box(root, "Info", UiKit.Panel, UiKit.Round);
            info.raycastTarget = false;
            info.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-330f, 16f), new Vector2(330f, 104f));
            infoText = UiKit.Label(info.transform, Help, 17, UiKit.Ink, TextAnchor.MiddleCenter);
            infoText.rectTransform.Fill(14f);
        }

        const float TileW = 86f, TileH = 110f, TileGap = 7f;

        Tile MakeTile(RectTransform parent, PartDef def, float x0, float y0)
        {
            var bg = UiKit.Box(parent, def.name, UiKit.ButtonBg, UiKit.Round);
            var rt = bg.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x0, y0 - TileH), new Vector2(x0 + TileW, y0));
            var group = bg.gameObject.AddComponent<CanvasGroup>();

            var picFrame = UiKit.Box(rt, "picture", UiKit.Well, UiKit.Round).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(5f, -81f), new Vector2(-5f, -5f));
            var tex = game.Icon(def.id);
            Graphic picture;
            if (tex != null)
            {
                var pic = UiKit.Rect("image", picFrame).Fill(4f).gameObject.AddComponent<RawImage>();
                pic.texture = tex;
                pic.raycastTarget = false;
                picture = pic;
            }
            else
            {
                picture = UiKit.Box(picFrame, "dot", def.color, UiKit.Circle);
                picture.rectTransform
                    .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-24f, -24f), new Vector2(24f, 24f));
            }
            var cost = UiKit.Box(picFrame, "cost", UiKit.Accent, UiKit.Circle).rectTransform
                .Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-25f, 1f), new Vector2(-1f, 25f));
            UiKit.Label(cost, def.cost.ToString(), 12, UiKit.AccentInk, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Label(rt, def.name, 13, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform
                .Place(Vector2.zero, new Vector2(1f, 0f), new Vector2(2f, 2f), new Vector2(-2f, 28f));

            // A locked part: the picture is shaded over and a padlock sits on it.
            var shade = UiKit.Box(picFrame, "locked", new Color(0.01f, 0.05f, 0.06f, 0.3f), UiKit.Round).rectTransform.Fill(0f);
            var padlock = UiKit.Box(shade, "padlock", Color.white, UiKit.Padlock);
            padlock.type = Image.Type.Simple;
            padlock.preserveAspect = true;
            padlock.raycastTarget = false;
            padlock.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-24f, -24f), new Vector2(24f, 24f));
            shade.gameObject.SetActive(false);

            var d = def;
            var trigger = bg.gameObject.AddComponent<EventTrigger>();
            AddTrigger(trigger, EventTriggerType.PointerDown, () => Pick(d, true));
            AddTrigger(trigger, EventTriggerType.PointerEnter, () =>
            {
                if (held != null) return;
                infoText.text = Locked(d) ? LockedHint : d.name + " (" + d.cost + " DNA): " + d.description;
            });
            AddTrigger(trigger, EventTriggerType.PointerExit, () => { if (held == null) infoText.text = Help; });
            return new Tile { def = def, go = bg.gameObject, group = group, bg = bg, frame = picFrame.GetComponent<Image>(), cost = cost.gameObject, locked = shade.gameObject, picture = picture, pictureColor = picture.color };
        }

        // ---------- Spine ----------

        const int DotCount = 7;
        const float ArrowGap = 0.6f;

        static Mesh ArrowMesh => MeshKit.Cached("spineArrow", b =>
        {
            MeshKit.Cone(b, Matrix4x4.identity, 4, 0.17f, 0.3f);
            MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0f, -0.16f), Vector3.zero, Vector3.one), 6, 0.06f, 0.18f, 0.06f);
        });
        static Mesh DotMesh => MeshKit.Cached("spineDot", b => MeshKit.Sphere(b, Matrix4x4.identity, 8, 5));

        void BuildSpine(Transform parent)
        {
            spine = new GameObject("Spine").transform;
            spine.SetParent(parent, false);
            for (int i = 0; i < DotCount; i++) spineDots.Add(Handle("dot", DotMesh));
            for (int i = 0; i < 2; i++) spineArrows[i] = Handle("arrow", ArrowMesh);
            spine.gameObject.SetActive(false);
        }

        Renderer Handle(string name, Mesh mesh)
        {
            var go = new GameObject(name);
            go.transform.SetParent(spine, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = CellAssets.glow;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        /// Lays the dots down the middle of the cell and the arrows past each end.
        /// The dots show only while the cursor is on the spine; an arrow shows only while the cursor is on it (or dragging it).
        void UpdateSpine(bool show, int hot)
        {
            if (spine == null || body == null) return;
            if (hideTag != hot)
            {
                hideTag = hot;
                PlaceTags();
            }
            float l = body.L, top = body.H + 0.08f;
            spine.position = body.transform.position;
            spine.rotation = body.transform.rotation;
            float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.12f;
            for (int i = 0; i < DotCount; i++)
            {
                float t = i / (DotCount - 1f) * 2f - 1f;
                var d = spineDots[i];
                d.enabled = show;
                // The dots ride on top of the body, following its curve.
                d.transform.localPosition = new Vector3(0f, top * Mathf.Sqrt(Mathf.Max(0f, 1f - t * t * 0.72f)), t * l * 0.85f);
                d.transform.localScale = Vector3.one * 0.1f;
                CellAssets.Tint(d, new Color(1f, 0.92f, 0.6f, 1f));
            }
            for (int i = 0; i < 2; i++)
            {
                var a = spineArrows[i];
                float dir = i == 0 ? 1f : -1f;
                a.enabled = hot == i;
                a.transform.localPosition = new Vector3(0f, 0.05f, dir * (l + ArrowGap));
                a.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, 0f, dir), Vector3.up);
                a.transform.localScale = Vector3.one * (hot == i ? 1.25f * pulse : 1f);
                CellAssets.Tint(a, hot == i ? new Color(1f, 0.85f, 0.35f, 1f) : new Color(1f, 0.95f, 0.75f, 1f));
            }
        }

        /// For preview screenshots: show the spine as if hovered, with the front arrow lit.
        public void PreviewSpine() => UpdateSpine(true, 0);

        /// True when the cursor is on the line of spine dots.
        bool OnSpine(Vector3 local) => Mathf.Abs(local.x) < 0.2f && Mathf.Abs(local.z) < body.L * 0.92f;

        /// Which spine arrow the cursor is over: 0 front, 1 back, -1 none.
        int ArrowUnder(Vector3 local)
        {
            for (int i = 0; i < 2; i++)
            {
                var p = new Vector3(0f, 0f, (i == 0 ? 1f : -1f) * (body.L + ArrowGap));
                if (new Vector2(local.x - p.x, local.z - p.z).magnitude < 0.3f) return i;
            }
            return -1;
        }

        void SetShape(float? length, float? width)
        {
            if (working == null) return;
            if (length.HasValue) working.length = Mathf.Clamp(length.Value, CellDesign.MinLength, CellDesign.MaxLength);
            if (width.HasValue) working.width = Mathf.Clamp(width.Value, CellDesign.MinWidth, CellDesign.MaxWidth);
            body.ApplyShape();
            PlaceCamera();
            Refresh();
        }


        static void AddTrigger(EventTrigger trigger, EventTriggerType type, System.Action action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }


        public static InputField MakeInput(RectTransform parent, int size)
        {
            var bg = UiKit.Box(parent, "input", UiKit.Panel, UiKit.Round);
            bg.rectTransform.Fill();
            var text = UiKit.Label(bg.transform, "", size, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            text.supportRichText = false;
            text.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(18f, 0f), new Vector2(-18f, 0f));
            var f = bg.gameObject.AddComponent<InputField>();
            f.textComponent = text;
            f.characterLimit = 24;
            f.targetGraphic = bg;
            return f;
        }

        // ---------- Open / close ----------

        public void Open(CellDesign design, int dna)
        {
            working = design.Clone();
            if (working.bodyType == BodyType.UShaped) working.bodyType = BodyType.Normal;
            budget = dna;
            held = null;
            yaw = 0f;
            open = true;
            body.Build(working);
            nameField.gameObject.SetActive(true);
            nameField.SetTextWithoutNotify(working.name);
            canvas.enabled = true;
            spine.gameObject.SetActive(true);
            UpdateSpine(false, -1);

            var z = Zones.All[game.zone];
            backdrop.ApplyZone(game.zone);
            RenderSettings.fogDensity = 0.012f;
            if (game.cam != null && game.cam.Cam != null) game.cam.Cam.backgroundColor = Color.Lerp(z.water, z.sky, 0.3f);
            PlaceCamera();
            Refresh();
        }

        /// Opens the editor as the new-game screen: the player names and builds their first cell with some DNA to spend,
        /// then Swim! starts the game.
        public void OpenNewGame(CellDesign design, int dna)
        {
            NewGame = true;
            newGameHint.gameObject.SetActive(true);
            doneBtn.GetComponentInChildren<Text>().text = "Swim!";
            Open(design, dna);
            nameField.Select();
            nameField.ActivateInputField();
        }

        /// Opens the editor on one of the designer's creatures. Done hands the edited creature back.
        public void OpenForCreature(CreatureEntry entry, System.Action<CreatureEntry> done)
        {
            creature = entry.Clone();
            creatureDone = done;
            dnaBox.gameObject.SetActive(false);
            sizeBox.gameObject.SetActive(true);
            Open(creature.design, 99999);
        }

        void SetSize(CreatureSize s)
        {
            if (creature == null) return;
            creature.size = s;
            Refresh();
        }

        void Close()
        {
            // A cell with no mouth would starve, so it can't leave the editor.
            if (!CreatureMode && CellStats.From(working).diet == Diet.None)
            {
                DropHeld(true);
                warnUntil = Time.time + 4f;
                return;
            }
            warnUntil = 0f;
            DropHeld(true);
            open = false;
            // Let go of the name box first: hiding the screen while its cursor is blinking makes Unity throw every frame.
            nameField.DeactivateInputField();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            nameField.gameObject.SetActive(false);
            spine.gameObject.SetActive(false);
            canvas.enabled = false;
            if (CreatureMode)
            {
                creature.design = working.Clone();
                var done = creatureDone;
                creatureDone = null;
                dnaBox.gameObject.SetActive(true);
                sizeBox.gameObject.SetActive(false);
                done(creature);
                return;
            }
            if (NewGame)
            {
                NewGame = false;
                newGameHint.gameObject.SetActive(false);
                doneBtn.GetComponentInChildren<Text>().text = "Done";
                if (string.IsNullOrWhiteSpace(working.name)) working.name = new CellDesign().name;
                game.FinishNewGame(working.Clone());
                return;
            }
            game.CloseEditor(working.Clone(), budget);
        }

        /// How far the view sits from a cell of the starting size, and how far scrolling can zoom in or out from there.
        public const float ViewDistance = 10.5f, MinZoom = 0.6f, MaxZoom = 1.7f;
        float viewZoom = 1f;

        /// How far the camera sits from the cell: far enough to see all of it (it backs off as the body gets longer or wider), times the scroll zoom.
        public float ViewDist => ViewDistance * viewZoom * Mathf.Max(1f, body != null && working != null ? Mathf.Max(body.L / CellBody.Length, body.W * 0.9f / CellBody.Width) : 1f);

        /// A small rounded tag with a word on it, centred on its anchored position.
        static RectTransform DirectionTag(Transform root, string word, Color bg, Color ink)
        {
            var box = UiKit.Box(root, word + " tag", bg, UiKit.Round);
            box.raycastTarget = false;
            var rt = box.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(word.Length * 13f + 34f, 34f);
            var t = UiKit.Label(rt, word, 18, ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.raycastTarget = false;
            t.rectTransform.Fill();
            return rt;
        }

        /// How far past the tip of the cell (and its parts) the Front and Back tags sit.
        public const float TagGap = 0.7f;

        /// Where the Front and Back tags point to on the stage: just ahead of the cell's front and just behind its back.
        public (Vector3 front, Vector3 back) TagSpots()
        {
            var c = body.transform.position;
            float ahead = body.L * body.transform.lossyScale.z, behind = ahead;
            foreach (var r in body.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                ahead = Mathf.Max(ahead, r.bounds.max.z - c.z);
                behind = Mathf.Max(behind, c.z - r.bounds.min.z);
            }
            return (c + Vector3.forward * (ahead + TagGap), c - Vector3.forward * (behind + TagGap));
        }

        /// Keeps the Front and Back tags on their spots as the view turns and the cell changes.
        void PlaceTags()
        {
            var cam = game.cam != null ? game.cam.Cam : null;
            if (cam == null || frontTag == null) return;
            var (front, back) = TagSpots();
            var area = (RectTransform)canvas.transform;
            void Put(RectTransform tag, Vector3 world, int which)
            {
                // The editor screen covers the same view as the camera, so a spot's place in the view is its place on the screen.
                var vp = cam.WorldToViewportPoint(world);
                bool show = vp.z > 0f && hideTag != which;
                tag.gameObject.SetActive(show);
                if (show) tag.anchoredPosition = new Vector2((vp.x - 0.5f) * area.rect.width, (vp.y - 0.5f) * area.rect.height);
            }
            Put(frontTag, front, 0);
            Put(backTag, back, 1);
        }

        void PlaceCamera()
        {
            if (game.cam == null || game.cam.Cam == null) return;
            var rot = Quaternion.Euler(58f, yaw, 0f);
            float dist = ViewDist;
            game.cam.Cam.transform.SetPositionAndRotation(StagePos - rot * Vector3.forward * dist, rot);
            PlaceTags();
        }

        // ---------- Editing ----------

        /// Letting go of the part being dragged: on the cell it goes on there; a part taken off the cell and let go
        /// elsewhere is removed (DNA back); a new part let go anywhere else is put back.
        public void LetGo(bool onCell, float angle)
        {
            if (held == null) return;
            if (onCell) Place(angle);
            else if (held.moving) RemoveHeld();
            else DropHeld(false);
        }

        public void Pick(PartDef def, bool dragging)
        {
            if (Locked(def))
            {
                // Stays up at the bottom for a few seconds.
                infoText.text = LockedHint;
                lockedHintUntil = Time.time + LockedHintTime;
                return;
            }
            if (def.cost > budget)
            {
                infoText.text = "Not enough DNA for " + def.name + ". It costs " + def.cost + ". Eat more food to earn DNA.";
                return;
            }
            DropHeld(true);
            held = new Held { def = def, dragging = dragging };
            ShowGhosts();
            infoText.text = def.name + ": " + def.description + "  Drop it on the cell. Right-click to cancel.";
        }

        void ShowGhosts()
        {
            KillGhosts();
            if (held == null) return;
            ghostA = PartFactory.Build(held.def, body.transform, false, working.bodyColor).transform;
            ghostB = PartFactory.Build(held.def, body.transform, true, working.bodyColor).transform;
        }

        void KillGhosts()
        {
            if (ghostA != null) CellAssets.Kill(ghostA.gameObject);
            if (ghostB != null) CellAssets.Kill(ghostB.gameObject);
            ghostA = ghostB = null;
        }

        /// Puts a part being moved back where it was, or just lets go of a new one.
        void DropHeld(bool restore)
        {
            if (held != null && held.moving && restore)
            {
                foreach (var p in held.originals) working.parts.Add(p);
                body.Build(working);
            }
            held = null;
            KillGhosts();
            infoText.text = Help;
        }

        static bool IsCentreLine(float angle) => Mathf.Abs(angle) < 7f || Mathf.Abs(angle) > 173f;

        static float Snap(float angle)
        {
            if (Mathf.Abs(angle) < 7f) return 0f;
            if (Mathf.Abs(angle) > 173f) return 180f;
            return angle;
        }

        /// Where an eye being placed goes, from the middle toward the edge (0 for other parts; see CellBody.Place).
        public float heldSpot;

        void Place(float angle)
        {
            angle = Snap(angle);
            bool twin = mirror && !IsCentreLine(angle);
            int count = twin ? 2 : 1;
            // A mirrored pair costs the same as one part; moving a part that is already paid for is free.
            int cost = held.moving ? 0 : held.def.cost;
            if (cost > budget)
            {
                infoText.text = "Not enough DNA for " + held.def.name + ".";
                return;
            }
            if (working.parts.Count + count > MaxParts)
            {
                infoText.text = "Your cell can hold " + MaxParts + " parts.";
                return;
            }
            budget -= cost;
            var a = working.Add(held.def.id, angle, held.scale);
            a.spot = heldSpot;
            if (twin)
            {
                var b = working.Add(held.def.id, -angle, held.scale);
                b.spot = heldSpot;
                a.pairUid = b.uid;
                b.pairUid = a.uid;
            }
            held = null;
            KillGhosts();
            infoText.text = Help;
            body.Build(working);
            Refresh();
        }

        List<PlacedPart> WithTwin(PlacedPart p)
        {
            var list = new List<PlacedPart> { p };
            if (p.pairUid != 0)
            {
                var twin = working.Find(p.pairUid);
                if (twin != null) list.Add(twin);
            }
            return list;
        }

        void PickUp(PlacedPart p)
        {
            var group = WithTwin(p);
            foreach (var q in group) working.parts.Remove(q);
            held = new Held { def = PartCatalog.Get(p.id), scale = p.scale, moving = true, dragging = true, paidCount = group.Count, originals = group };
            body.Build(working);
            ShowGhosts();
            infoText.text = "Moving " + held.def.name + ". Drop it on the cell, or away from the cell to remove it.";
        }

        void Remove(PlacedPart p)
        {
            var group = WithTwin(p);
            foreach (var q in group) working.parts.Remove(q);
            // A mirrored pair was paid for once, so it gives back the price of one part.
            budget += PartCatalog.Get(p.id).cost;
            hoverUid = 0;
            body.Build(working);
            Refresh();
        }

        void Resize(PlacedPart p, float delta)
        {
            foreach (var q in WithTwin(p)) q.scale = Mathf.Clamp(q.scale + delta, 0.6f, 1.6f);
            body.Build(working);
            Refresh();
        }

        void SetColor(Color c)
        {
            if (working == null) return;
            working.bodyColor = new Color(c.r, c.g, c.b, 0.62f);
            body.ApplyColor();
            Refresh();
        }

        public void SetTexture(BodyTexture k)
        {
            if (working == null) return;
            working.bodyTexture = k;
            body.Build(working);
            Refresh();
        }

        public void SetBodyType(BodyType t)
        {
            if (working == null) return;
            working.bodyType = t;
            body.Build(working);
            Refresh();
        }

        void ToggleMirror()
        {
            mirror = !mirror;
            Refresh();
        }

        static void Lit(Button b, bool on)
        {
            b.GetComponent<Image>().color = on ? UiKit.Accent : UiKit.ButtonBg;
            b.GetComponentInChildren<Text>().color = on ? UiKit.AccentInk : UiKit.Ink;
            // Dark writing on the lit button reads better without the text shadow.
            var shadow = b.GetComponentInChildren<Shadow>();
            if (shadow != null) shadow.enabled = !on;
        }

        public void Refresh()
        {
            if (working == null) return;
            dnaText.text = budget.ToString();
            mirrorLabel.text = mirror ? "Mirror on" : "Mirror off";
            foreach (var (b, v) in textureButtons) Lit(b, working.bodyTexture == v);
            foreach (var (b, v) in typeButtons) Lit(b, working.bodyType == v);

            foreach (var t in tiles)
            {
                // Dev-only parts (like the stalk eye) only show up in the creature maker.
                t.go.SetActive(!t.def.devOnly || CreatureMode);
                bool locked = Locked(t.def);
                t.locked.SetActive(locked);
                t.cost.SetActive(!locked);
                // A locked part shows only as a dark shape.
                t.picture.color = locked ? new Color(0.02f, 0.1f, 0.11f, 1f) : t.pictureColor;
                t.group.alpha = 1f;
                bool afford = locked || t.def.cost <= budget;
                t.bg.color = afford ? UiKit.ButtonBg : TooDear;
                t.frame.color = afford ? UiKit.Well : TooDearFrame;
            }

            var s = CellStats.From(working);
            dietText.text = s.diet switch
            {
                Diet.Herbivore => "Eats seaweed",
                Diet.Carnivore => "Eats meat",
                Diet.Omnivore => "Eats seaweed and meat",
                _ => "Needs a mouth to eat",
            };
            dietText.color = s.diet == Diet.None ? new Color(1f, 0.5f, 0.45f) : UiKit.Ink;
            bool blocked = !CreatureMode && s.diet == Diet.None;
            doneBtn.GetComponent<Image>().color = blocked ? UiKit.ButtonBg : UiKit.Accent;
            doneBtn.GetComponentInChildren<Text>().color = blocked ? UiKit.Muted : UiKit.AccentInk;
            foreach (var (size, bg, label) in sizeButtons)
            {
                bool on = creature != null && creature.size == size;
                bg.color = on ? UiKit.Accent : UiKit.ButtonBg;
                label.color = on ? UiKit.AccentInk : UiKit.Ink;
            }
            sightText.text = s.sight > 0f ? "Can see" : "Blind: add an eye to see";
            sightText.color = s.sight > 0f ? UiKit.Muted : new Color(1f, 0.5f, 0.45f);
            foreach (var (stat, fill, value) in meters)
            {
                float v, max;
                switch (stat)
                {
                    case "Speed": v = s.speed; max = 10f; break;
                    case "Turning": v = s.turn; max = 500f; break;
                    case "Bite": v = s.bite; max = 3f; break;
                    case "Dash": v = s.dash; max = 3f; break;
                    case "Defence": v = s.spike + s.toxin + s.spark; max = 6f; break;
                    default: v = s.sight; max = 4f; break;
                }
                UiKit.SetMeter(fill, v / max, 2f);
                value.text = stat == "Turning" ? Mathf.RoundToInt(v).ToString() : v.ToString("0.0");
            }
        }

        // ---------- Mouse ----------

        bool CursorOnStage(out Vector3 local)
        {
            local = default;
            var cam = game.cam != null ? game.cam.Cam : null;
            var mouse = Mouse.current;
            if (cam == null || mouse == null) return false;
            var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
            if (!new Plane(Vector3.up, StagePos).Raycast(ray, out float d)) return false;
            local = body.transform.InverseTransformPoint(ray.GetPoint(d));
            return true;
        }

        /// How far out a spot is, compared with the body's edge in that direction (1 = on the edge).
        float EllipseRadius(Vector3 p) => body.EdgeRatio(p);

        void Update()
        {
            if (!open) return;
            PlaceTags();
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (mouse == null) return;

            bool overUi = game.PointerOverUI;
            bool onStage = CursorOnStage(out var local);
            float er = onStage ? EllipseRadius(local) : 99f;
            // (On a U the measure is across the tube, so anywhere over the tube counts, its middle too.)
            bool onCell = onStage && !overUi && (er > 0.3f || body.Type == BodyType.UShaped) && er < 1.9f;
            float angle = body.AngleAt(local);
            // Eyes go where you point: high on top, or further out down the side (never underneath).
            heldSpot = held != null && held.def.onTop && onStage ? body.SpotAt(local) : 0f;
            // The part exactly under the cursor, by its real shape and size.
            var cam = game.cam != null ? game.cam.Cam : null;
            var underCursor = held == null && spineDrag < 0 && !overUi && cam != null
                ? body.PartUnder(cam.ScreenPointToRay(mouse.position.ReadValue())) : null;

            if (kb != null && kb.escapeKey.wasPressedThisFrame) DropHeld(true);

            if (held != null)
            {
                if (ghostA != null)
                {
                    if (onCell)
                    {
                        float a = Snap(angle);
                        body.Place(ghostA, held.def, a, held.scale, heldSpot);
                        bool twin = mirror && !IsCentreLine(a);
                        ghostB.gameObject.SetActive(twin);
                        if (twin) body.Place(ghostB, held.def, -a, held.scale, heldSpot);
                    }
                    else
                    {
                        ghostA.localPosition = onStage ? local : new Vector3(0f, 0f, 3f);
                        ghostA.localRotation = Quaternion.identity;
                        ghostA.localScale = Vector3.one * held.scale;
                        ghostB.gameObject.SetActive(false);
                    }
                }

                if (mouse.rightButton.wasPressedThisFrame) DropHeld(true);
                else if (held.dragging && mouse.leftButton.wasReleasedThisFrame) LetGo(onCell, angle);
                else if (mouse.leftButton.wasPressedThisFrame && !overUi)
                {
                    if (onCell) Place(angle);
                    else if (held.moving) RemoveHeld();
                    else DropHeld(false);
                }
                body.SetHighlight(0);
                UpdateSpine(false, -1);
            }
            else if (spineDrag >= 0)
            {
                // Dragging an arrow: the spine reaches to the cursor, both ends stretch together.
                infoText.text = "Spine length " + working.length.ToString("0.00") + "x. Let go to keep it.";
                if (onStage)
                {
                    float reach = Mathf.Abs(local.z) - ArrowGap;
                    SetShape(reach / body.BaseL, null);
                }
                if (!mouse.leftButton.isPressed) spineDrag = -1;
                body.SetHighlight(0);
                UpdateSpine(false, spineDrag);
            }
            else if (!orbiting && !overUi && onStage && (ArrowUnder(local) >= 0 || OnSpine(local)) && underCursor == null)
            {
                // Over the spine: drag an end arrow to make it longer or shorter, scroll to make the body thinner or wider.
                int arrow = ArrowUnder(local);
                hoverUid = 0;
                body.SetHighlight(0);
                UpdateSpine(arrow < 0, arrow);
                infoText.text = arrow >= 0
                    ? "Drag the arrow to make the spine longer or shorter."
                    : "Spine: drag an end arrow to make it longer or shorter, scroll to make the body thinner or wider.";
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    SetShape(null, working.width + (scroll > 0 ? 0.05f : -0.05f));
                }
                if (arrow >= 0 && mouse.leftButton.wasPressedThisFrame)
                {
                    spineDrag = arrow;
                }
            }
            else
            {
                UpdateSpine(false, -1);
                var hover = underCursor;
                hoverUid = hover != null ? hover.uid : 0;
                body.SetHighlight(hoverUid);
                if (hover != null && !orbiting)
                {
                    var def = PartCatalog.Get(hover.id);
                    infoText.text = def.name + ": " + def.description + "  Drag to move, right-click to remove, scroll to resize.";
                    float scroll = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > 0.01f) Resize(hover, scroll > 0 ? 0.1f : -0.1f);
                    if (mouse.leftButton.wasPressedThisFrame) PickUp(hover);
                    else if (mouse.rightButton.wasPressedThisFrame) Remove(hover);
                }
                else
                {
                    if (!orbiting && !overUi) infoText.text = Help;
                    if (mouse.leftButton.wasPressedThisFrame && !overUi) orbiting = true;
                    // Scroll over empty space to zoom the view in or out.
                    float zoomScroll = mouse.scroll.ReadValue().y;
                    if (!overUi && Mathf.Abs(zoomScroll) > 0.01f)
                    {
                        viewZoom = Mathf.Clamp(viewZoom * (zoomScroll > 0 ? 0.9f : 1.1f), MinZoom, MaxZoom);
                        PlaceCamera();
                    }
                }
            }

            // The no-mouth warning stays up in red for a few seconds, even if the cursor moves.
            bool warn = Time.time < warnUntil;
            if (warn) infoText.text = NoMouth;
            else if (Time.time < lockedHintUntil) infoText.text = LockedHint;
            infoText.color = warn ? WarnRed : UiKit.Ink;

            if (!mouse.leftButton.isPressed) orbiting = false;
            if (orbiting)
            {
                yaw += mouse.delta.ReadValue().x * 0.3f;
                PlaceCamera();
            }
        }

        void RemoveHeld()
        {
            if (held.paidCount > 0) budget += held.def.cost;
            DropHeld(false);
            body.Build(working);
            Refresh();
        }
    }
}

using System.Collections.Generic;
using Spork.Cell;
using Spork.Fish;
using Spork.FishStage;
using Spork.Gameplay;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Spork.UI
{
    /// The fish editor: the fish turns on a sandy stand, parts are dragged onto it from the list on the left, the spine is
    /// stretched with the arrows at its ends and each section is made fatter or thinner with the dot on top of it.
    /// The same screen is the designer's fish maker (no DNA, a kind picker, and the dev-only parts).
    public class FishEditor : MonoBehaviour
    {
        /// The stand is far off to the side of the bay, where nothing in the bay can be seen or cast a shadow.
        public static readonly Vector3 StagePos = new Vector3(600f, -10f, 0f);

        static readonly Color[] Swatches =
        {
            new Color(0.45f, 0.86f, 0.74f), new Color(0.45f, 0.76f, 0.96f), new Color(0.66f, 0.9f, 0.42f), new Color(1f, 0.62f, 0.74f),
            new Color(1f, 0.6f, 0.45f), new Color(0.72f, 0.6f, 0.98f), new Color(1f, 0.85f, 0.42f), new Color(0.9f, 0.95f, 0.95f),
        };

        /// The part list's groups, top to bottom (ink and the looks-only parts share the last row).
        static readonly FishPartGroup[][] Groups =
        {
            new[] { FishPartGroup.Mouth }, new[] { FishPartGroup.Fins }, new[] { FishPartGroup.Eyes },
            new[] { FishPartGroup.Defence, FishPartGroup.Decoration },
        };

        public const string Help = "Drag a part onto your fish. Drag an arrow to make it longer or shorter, a dot to make it fatter or thinner. Drag empty space to turn it.";
        public const string NoMouth = "Your fish needs a mouth to eat. Add one before you swim.";
        static readonly Color WarnRed = new Color(1f, 0.5f, 0.45f);
        static readonly Color TooDear = new Color(0.95f, 0.16f, 0.2f, 1f);

        class Held
        {
            public FishPartDef def;
            public float scale = 1f;
            public bool dragging, moving;
        }

        class Tile
        {
            public FishPartDef def;
            public GameObject go;
            public Image bg;
        }

        FishStageGame game;
        public FishBody body;
        Canvas canvas;
        public FishDesign working;
        public int budget;
        bool open, mirror = true, orbiting;
        public float yaw = 125f, pitch = 14f, zoom = 1f;
        Held held;
        /// True while a part is being dragged.
        public bool Holding => held != null;
        Transform ghostA, ghostB;
        readonly List<Tile> tiles = new List<Tile>();
        readonly List<(string stat, RectTransform fill, Text value)> meters = new List<(string, RectTransform, Text)>();
        public readonly List<(Button button, BodyTexture value)> textureButtons = new List<(Button, BodyTexture)>();
        public readonly List<(Button button, FishShape value)> shapeButtons = new List<(Button, FishShape)>();
        readonly List<(FishKind kind, Image bg, Text label)> kindButtons = new List<(FishKind, Image, Text)>();
        Text dnaText, infoText, dietText, sightText, newHint, mirrorLabel;
        InputField nameField;
        Button doneBtn;
        RectTransform dnaBox, kindBox;
        float warnUntil;

        // The spine handles: a dot over each section, and an arrow at each end.
        readonly List<Transform> dots = new List<Transform>();
        Transform headArrow, tailArrow;
        /// What's being dragged: -1 nothing, 0..n-1 a section's dot, 100 the head arrow, 101 the tail arrow.
        int dragHandle = -1;
        float dragStretch;
        Vector2 lastMouse;

        // The designer's fish maker.
        FishEntry entry;
        System.Action<FishEntry> makerDone;
        public bool MakerMode => makerDone != null;
        public bool NewFish { get; private set; }
        public bool IsOpen => open;
        public Canvas Canvas => canvas;

        public void Init(FishStageGame g)
        {
            game = g;
            var stage = new GameObject("Fish editor stage").transform;
            stage.position = StagePos;

            // A round sandy mound under the fish with a little garden round its edge, and a soft light on it.
            var stand = new GameObject("stand");
            stand.transform.SetParent(stage, false);
            stand.transform.localPosition = new Vector3(0f, -1.15f, 0f);
            stand.AddComponent<MeshFilter>().sharedMesh = MeshKit.CachedMesh("editorMound", Mound);
            stand.AddComponent<MeshRenderer>().sharedMaterial = game.sandMaterial;
            SeaGarden.Around(stand.transform, MoundRadius, MoundHeight);
            if (game.blobMaterial != null)
            {
                var glow = new GameObject("light pool");
                glow.transform.SetParent(stage, false);
                glow.transform.localPosition = new Vector3(0f, -1.13f, 0f);
                glow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                glow.transform.localScale = Vector3.one * 6f;
                glow.AddComponent<MeshFilter>().sharedMesh = FoodSpawner.Quad;
                var gr = glow.AddComponent<MeshRenderer>();
                gr.sharedMaterial = game.blobMaterial;
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_BaseColor", new Color(0.85f, 1f, 0.95f, 0.35f));
                mpb.SetFloat("_Softness", 1f);
                gr.SetPropertyBlock(mpb);
            }

            var fish = new GameObject("Editor fish");
            fish.transform.SetParent(stage, false);
            body = fish.AddComponent<FishBody>();

            headArrow = Handle(stage, "head arrow", true);
            tailArrow = Handle(stage, "tail arrow", true);
            stage.gameObject.SetActive(false);
            this.stage = stage;

            canvas = UiKit.MakeCanvas(gameObject, 20);
            BuildUi(canvas.transform);
            canvas.enabled = false;
        }

        Transform stage;

        const float MoundRadius = 2.3f;
        /// The top of the mound at a distance from its middle: nearly flat, then rounding down.
        static float MoundHeight(float d) => -0.05f * d * d / (MoundRadius * MoundRadius) - 0.45f * Mathf.Pow(Mathf.Clamp01(d / MoundRadius), 7f);

        /// A round heap of sand, coming down to a rough point underneath, so it seems to hang in the water.
        static Mesh Mound()
        {
            const int around = 48, rings = 26;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int i = 0; i <= rings; i++)
            {
                float k = i / (float)rings;
                bool top = k <= 0.6f;
                float d = top ? k / 0.6f * MoundRadius : MoundRadius * Mathf.Pow(1f - (k - 0.6f) / 0.4f, 0.7f);
                float y = top ? MoundHeight(d) : MoundHeight(MoundRadius) - 1.1f * Mathf.Pow((k - 0.6f) / 0.4f, 1.3f);
                for (int j = 0; j < around; j++)
                {
                    float a = j * 2f * Mathf.PI / around;
                    float r = d * (1f + (top ? 0.03f * k : 0.12f) * Mathf.Sin(a * 5f + 1f) + (top ? 0f : 0.07f * Mathf.Sin(a * 11f + k * 9f)));
                    v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
                    uv.Add(new Vector2(Mathf.Cos(a) * (d + (top ? 0f : k)), Mathf.Sin(a) * (d + (top ? 0f : k))) * 0.22f);
                }
            }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < around; j++)
                {
                    int j1 = (j + 1) % around, a = i * around + j, b = i * around + j1, c = a + around, d = b + around;
                    t.AddRange(new[] { a, b, c, b, d, c });
                }
            var m = new Mesh();
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static Mesh ArrowMesh => MeshKit.Cached("fishSpineArrow", b =>
        {
            MeshKit.Cone(b, Matrix4x4.identity, 28, 0.13f, 0.24f);
            MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0f, -0.13f), Vector3.zero, Vector3.one), 20, 0.045f, 0.15f, 0.045f);
        });
        static Mesh DotMesh => MeshKit.Cached("fishSpineDot", b => MeshKit.Sphere(b, Matrix4x4.identity, 24, 14));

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

            // The fish maker's kind picker sits where the DNA does.
            kindBox = UiKit.Box(root, "Kind", UiKit.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -100f), new Vector2(316f, -12f));
            UiKit.Label(kindBox, "Kind of fish", 15, UiKit.Muted, TextAnchor.UpperLeft, FontStyle.Bold).rectTransform
                .Place(Vector2.zero, Vector2.one, new Vector2(20f, 0f), new Vector2(-16f, -10f));
            var kinds = new[] { FishKind.Prey, FishKind.Normal, FishKind.Predator, FishKind.Peer };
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

            // Left of the name: a die that rolls a random name (always with at least two vowels).
            var dice = UiKit.Btn(root, "Random name", "", 12, new Color(0.96f, 0.97f, 0.93f), UiKit.Ink, RollName);
            var die = dice.GetComponent<RectTransform>().Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-232f, -80f), new Vector2(-180f, -28f));
            foreach (var (px, py) in new[] { (0.27f, 0.27f), (0.73f, 0.27f), (0.5f, 0.5f), (0.27f, 0.73f), (0.73f, 0.73f) })
            {
                var pip = UiKit.Box(die, "pip", new Color(0.08f, 0.2f, 0.22f), UiKit.Circle);
                pip.raycastTarget = false;
                pip.rectTransform.Place(new Vector2(px, py), new Vector2(px, py), new Vector2(-5f, -5f), new Vector2(5f, 5f));
            }
            var diceHover = dice.gameObject.AddComponent<EventTrigger>();
            AddTrigger(diceHover, EventTriggerType.PointerEnter, () => { if (held == null) infoText.text = "Roll a random name."; });
            AddTrigger(diceHover, EventTriggerType.PointerExit, () => { if (held == null) infoText.text = Help; });

            newHint = UiKit.Label(root, "Your cell has become a fish! Change it as you like, then press Swim!", 19, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            newHint.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-360f, -124f), new Vector2(360f, -92f));
            newHint.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.6f);
            newHint.gameObject.SetActive(false);

            doneBtn = UiKit.Btn(root, "Done", "Done", 24, UiKit.Accent, UiKit.AccentInk, Close);
            doneBtn.GetComponent<RectTransform>().Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-148f, -88f), new Vector2(-16f, -24f));
            var mirrorBtn = UiKit.Btn(root, "Mirror", "Mirror on", 19, UiKit.Panel, UiKit.Ink, () => { mirror = !mirror; Refresh(); });
            mirrorBtn.GetComponent<RectTransform>().Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-290f, -88f), new Vector2(-158f, -24f));
            mirrorLabel = mirrorBtn.GetComponentInChildren<Text>();

            // Left: the parts.
            var left = UiKit.Box(root, "Parts", UiKit.Panel, UiKit.Round).rectTransform
                .Place(Vector2.zero, new Vector2(0f, 1f), new Vector2(16f, 16f), new Vector2(316f, -112f));
            float y = -12f;
            for (int gi = 0; gi < Groups.Length; gi++)
            {
                int n = 0;
                foreach (var def in FishPartCatalog.All)
                {
                    if (System.Array.IndexOf(Groups[gi], def.group) < 0) continue;
                    var t = MakeTile(left, def, 12f + (n % 3) * (TileW + TileGap), y - (n / 3) * (TileH + TileGap));
                    tiles.Add(t);
                    if (!def.devOnly) n++;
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

            // Right: what the fish can do, its colour, skin and shape.
            var right = UiKit.Box(root, "Fish", UiKit.Panel, UiKit.Round).rectTransform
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
            foreach (var stat in new[] { "Speed", "Turning", "Bite", "Sprint", "Ink" })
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
            for (int i = 0; i < 4; i++)
            {
                var v = shapes[i];
                shapeButtons.Add((Choice(shapeRow, i, v.ToString(), () => SetShape(v)), v));
            }

            var info = UiKit.Box(root, "Info", UiKit.Panel, UiKit.Round);
            info.raycastTarget = false;
            info.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-340f, 16f), new Vector2(340f, 104f));
            infoText = UiKit.Label(info.transform, Help, 17, UiKit.Ink, TextAnchor.MiddleCenter);
            infoText.rectTransform.Fill(14f);
        }

        const float TileW = 86f, TileH = 110f, TileGap = 7f;

        Tile MakeTile(RectTransform parent, FishPartDef def, float x0, float y0)
        {
            var bg = UiKit.Box(parent, def.name, UiKit.ButtonBg, UiKit.Round);
            var rt = bg.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x0, y0 - TileH), new Vector2(x0 + TileW, y0));
            var picFrame = UiKit.Box(rt, "picture", UiKit.Well, UiKit.Round).rectTransform
                .Place(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(5f, -81f), new Vector2(-5f, -5f));
            var tex = game.Icon(def.id);
            if (tex != null)
            {
                var pic = UiKit.Rect("image", picFrame).Fill(4f).gameObject.AddComponent<RawImage>();
                pic.texture = tex;
                pic.raycastTarget = false;
            }
            else
            {
                UiKit.Box(picFrame, "dot", def.color, UiKit.Circle).rectTransform
                    .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-24f, -24f), new Vector2(24f, 24f));
            }
            var cost = UiKit.Box(picFrame, "cost", UiKit.Accent, UiKit.Circle).rectTransform
                .Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-25f, 1f), new Vector2(-1f, 25f));
            UiKit.Label(cost, def.cost.ToString(), 12, UiKit.AccentInk, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Label(rt, def.name, 13, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold).rectTransform
                .Place(Vector2.zero, new Vector2(1f, 0f), new Vector2(2f, 2f), new Vector2(-2f, 28f));

            var d = def;
            var trigger = bg.gameObject.AddComponent<EventTrigger>();
            AddTrigger(trigger, EventTriggerType.PointerDown, () => Pick(d, true));
            AddTrigger(trigger, EventTriggerType.PointerEnter, () => { if (held == null) infoText.text = d.name + " (" + d.cost + " DNA): " + d.description; });
            AddTrigger(trigger, EventTriggerType.PointerExit, () => { if (held == null) infoText.text = Help; });
            return new Tile { def = def, go = bg.gameObject, bg = bg };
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

        float savedFog;

        /// Opens the editor on the player's fish. newFish: the first time, straight after the cell stage (the button says Swim!).
        public void Open(FishDesign design, int dna, bool newFish = false)
        {
            working = design.Clone();
            budget = dna;
            held = null;
            dragHandle = -1;
            yaw = 125f; pitch = 14f; zoom = 1f;
            NewFish = newFish;
            open = true;
            stage.gameObject.SetActive(true);
            body.Build(working);
            body.swim = 0f;
            RebuildHandles();
            nameField.gameObject.SetActive(true);
            nameField.SetTextWithoutNotify(working.name);
            newHint.gameObject.SetActive(newFish);
            doneBtn.GetComponentInChildren<Text>().text = newFish ? "Swim!" : "Done";
            dnaBox.gameObject.SetActive(!MakerMode);
            kindBox.gameObject.SetActive(MakerMode);
            canvas.enabled = true;
            savedFog = RenderSettings.fogDensity;
            RenderSettings.fogDensity = 0.012f;
            PlaceCamera();
            Refresh();
        }

        /// Opens the editor on one of the designer's fish. Done hands the edited fish back.
        public void OpenForMaker(FishEntry e, System.Action<FishEntry> done)
        {
            entry = e.Clone();
            makerDone = done;
            Open(entry.design, 99999);
        }

        public void Close()
        {
            if (!MakerMode && FishStats.From(working).diet == Diet.None)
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
            // Let go of the name box and hide it before hiding the screen: a blinking cursor on a hidden screen makes
            // Unity throw "Object reference not set to an instance of an object" every frame.
            nameField.DeactivateInputField();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            nameField.gameObject.SetActive(false);
            canvas.enabled = false;
            stage.gameObject.SetActive(false);
            RenderSettings.fogDensity = savedFog;
            if (string.IsNullOrWhiteSpace(working.name)) working.name = new FishDesign().name;
            if (MakerMode)
            {
                entry.design = working.Clone();
                var done = makerDone;
                makerDone = null;
                done(entry);
                return;
            }
            game.CloseEditor(working.Clone(), budget);
        }

        public const float ViewDistance = 4.6f, MinZoom = 0.55f, MaxZoom = 1.8f;

        /// The camera circles the stand, far enough back to see the whole fish.
        public void PlaceCamera()
        {
            var cam = game.cam != null ? game.cam.Cam : null;
            if (cam == null) return;
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            float dist = ViewDistance * zoom * Mathf.Max(1f, body.Length / 2.2f, body.Radius / 0.9f);
            cam.transform.SetPositionAndRotation(StagePos - rot * Vector3.forward * dist, rot);
        }

        // ---------- Changing the fish ----------

        void Rebuild()
        {
            body.Build(working);
            RebuildHandles();
            Refresh();
        }

        /// The die: a new made-up name with at least two vowels, different from the one there now.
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
            Rebuild(); // the mouth changes colour with the body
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

        int Cost(FishPartDef def) => MakerMode ? 0 : def.cost;

        /// Letting go of the part being dragged: on the fish it goes on there; anywhere else it is put back.
        public void LetGo(bool onBody, float along, float around)
        {
            if (held == null) return;
            var h = held;
            DropHeld();
            if (onBody && !PlacePart(h.def, along, around, h.scale)) infoText.text = "Not enough DNA for that.";
        }

        public void Pick(FishPartDef def, bool dragging)
        {
            if (Cost(def) > budget)
            {
                infoText.text = "Not enough DNA for " + def.name + ". It costs " + def.cost + ". Eat more food to earn DNA.";
                return;
            }
            DropHeld();
            held = new Held { def = def, dragging = dragging };
            ghostA = Ghost(def, false);
            ghostB = Ghost(def, true);
            infoText.text = "Drag the " + def.name.ToLower() + " onto your fish and let go to put it there. Let go anywhere else to put it back.";
        }

        Transform Ghost(FishPartDef def, bool mirrored)
        {
            var go = FishPartFactory.Build(def, body.transform, mirrored, working.bodyColor, working.bodyTexture);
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

        /// Eyes: how far down the side they can go (degrees from the top of the back; 180 is the belly), and how close to the
        /// top line an eye snaps onto it (one eye in the middle, no mirror twin).
        public const float EyeLowest = 125f, EyeTopSnap = 9f;

        /// Where a part dropped at a spot would go: the ends for mouths and tails, the back line for top parts.
        public static (float along, float around) Settle(FishPartDef def, float along, float around)
        {
            switch (def.mount)
            {
                case FishPartDef.Mount.Tip: return (1f, 0f);
                case FishPartDef.Mount.Tail: return (0f, 0f);
                case FishPartDef.Mount.Top: return (Mathf.Clamp(along, 0.08f, 0.95f), 0f);
                default:
                    // Eyes go anywhere but the belly: on the back, on top or down the sides.
                    if (def.group == FishPartGroup.Eyes)
                    {
                        float up = Mathf.Abs(Mathf.DeltaAngle(0f, around));
                        if (up < EyeTopSnap) return (Mathf.Clamp(along, 0.05f, 0.97f), 0f);
                        return (Mathf.Clamp(along, 0.05f, 0.97f), Mathf.Sign(Mathf.DeltaAngle(0f, around)) * Mathf.Min(up, EyeLowest));
                    }
                    // Side parts go anywhere on the flanks (not right on the back or the belly).
                    float side = Mathf.Sign(around == 0f ? 1f : around);
                    return (Mathf.Clamp(along, 0.05f, 0.97f), side * Mathf.Clamp(Mathf.Abs(around), 25f, 155f));
            }
        }

        /// Puts a part on the fish (its mirror twin too, when Mirror is on). A mouth or tail replaces the one there already.
        /// Returns false if there isn't enough DNA.
        public bool PlacePart(FishPartDef def, float along, float around, float scale = 1f)
        {
            (along, around) = Settle(def, along, around);
            bool twin = mirror && def.mount == FishPartDef.Mount.Side && Mathf.Abs(around) > 0.5f;
            // A mirrored pair costs the same as one part.
            int cost = Cost(def);
            int refund = 0;
            var replaced = new List<FishPart>();
            if (def.mount == FishPartDef.Mount.Tip || def.mount == FishPartDef.Mount.Tail)
                foreach (var p in working.parts)
                {
                    var d = FishPartCatalog.Get(p.id);
                    if (d != null && d.mount == def.mount) { replaced.Add(p); refund += Cost(d); }
                }
            if (cost > budget + refund) return false;
            warnUntil = 0f;
            infoText.text = Help;
            infoText.color = UiKit.Ink;
            foreach (var p in replaced) working.parts.Remove(p);
            budget += refund - cost;
            if (twin) working.AddPair(def.id, along, around, scale);
            else working.Add(def.id, along, around, scale);
            Rebuild();
            return true;
        }

        /// Takes a part off (with its twin) and gives its DNA back.
        public void RemovePart(FishPart p)
        {
            var def = FishPartCatalog.Get(p.id);
            // A pair cost the same as one part, so it gives back the same.
            budget += Cost(def);
            working.RemovePart(p.uid);
            Rebuild();
        }

        public void Resize(FishPart p, float by)
        {
            p.scale = Mathf.Clamp(p.scale + by, 0.5f, 1.8f);
            var twin = p.pairUid != 0 ? working.Find(p.pairUid) : null;
            if (twin != null) twin.scale = p.scale;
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

        public bool Stretch(int by)
        {
            if (!working.Lengthen(by)) return false;
            Rebuild();
            return true;
        }

        // ---------- Pointing at the fish ----------

        /// Where a ray from the camera first meets the fish's skin, as along (0 tail .. 1 head) and around (degrees).
        public bool HitBody(Ray worldRay, out float along, out float around)
        {
            along = around = 0f;
            var t = body.transform;
            var o = t.InverseTransformPoint(worldRay.origin);
            var dir = t.InverseTransformDirection(worldRay.direction).normalized;
            float zTail = body.SectionZ(working.sections.Count - 1) - 0.12f, zHead = body.SectionZ(0) + 0.12f;
            bool Inside(Vector3 p)
            {
                if (p.z < zTail || p.z > zHead) return false;
                var r = body.RadiiAt(p.z);
                float y = p.y < 0f ? p.y / 0.88f : p.y;
                float ex = p.x / Mathf.Max(0.02f, r.x), ey = y / Mathf.Max(0.02f, r.y);
                return ex * ex + ey * ey <= 1f;
            }
            float step = 0.01f, prev = 0f;
            for (float d = 0f; d < 40f; d += step)
            {
                if (Inside(o + dir * d))
                {
                    float lo = prev, hi = d;
                    for (int k = 0; k < 10; k++) { float m = (lo + hi) * 0.5f; if (Inside(o + dir * m)) hi = m; else lo = m; }
                    var p = o + dir * hi;
                    float zA = body.SectionZ(working.sections.Count - 1), zB = body.SectionZ(0);
                    along = Mathf.Clamp01(Mathf.InverseLerp(zA, zB, p.z));
                    around = Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg;
                    return true;
                }
                prev = d;
            }
            return false;
        }

        void RebuildHandles()
        {
            while (dots.Count < working.sections.Count) dots.Add(Handle(stage, "section dot", false));
            for (int i = 0; i < dots.Count; i++) dots[i].gameObject.SetActive(i < working.sections.Count);
            PlaceHandles(-1);
        }

        Vector3 DotLocal(int i) => new Vector3(0f, working.sections[i].height + 0.16f, body.SectionZ(i));

        void PlaceHandles(int hot)
        {
            var t = body.transform;
            for (int i = 0; i < working.sections.Count; i++)
            {
                dots[i].position = t.TransformPoint(DotLocal(i));
                dots[i].localScale = Vector3.one * (hot == i ? 0.11f : 0.075f);
                Tint(dots[i], hot == i ? UiKit.Accent : new Color(1f, 1f, 1f, 0.9f));
            }
            float gapHead = 0.55f, gapTail = 0.75f;
            headArrow.position = t.TransformPoint(new Vector3(0f, 0f, body.HeadZ + gapHead));
            headArrow.rotation = t.rotation;
            tailArrow.position = t.TransformPoint(new Vector3(0f, 0f, body.TailZ - gapTail));
            tailArrow.rotation = t.rotation * Quaternion.Euler(0f, 180f, 0f);
            Tint(headArrow, hot == 100 ? UiKit.Accent : new Color(1f, 1f, 1f, 0.9f));
            Tint(tailArrow, hot == 101 ? UiKit.Accent : new Color(1f, 1f, 1f, 0.9f));
        }

        static void Tint(Transform t, Color c) => CellAssets.Tint(t.GetComponent<Renderer>(), c);

        /// The handle closest to the cursor on the screen, if it's within reach (-1 if none).
        public int HandleAt(Vector2 screen)
        {
            var cam = game.cam.Cam;
            float reach = 22f * Mathf.Max(0.6f, Screen.height / 1080f);
            int best = -1;
            float bestD = reach;
            void Try(Vector3 world, int id)
            {
                var s = cam.WorldToScreenPoint(world);
                if (s.z <= 0f) return;
                float d = Vector2.Distance(screen, s);
                if (d < bestD) { bestD = d; best = id; }
            }
            for (int i = 0; i < working.sections.Count; i++) Try(dots[i].position, i);
            Try(headArrow.position, 100);
            Try(tailArrow.position, 101);
            return best;
        }

        /// The screen spot of a handle (for the checks).
        public Vector2 HandleScreen(int id)
        {
            var w = id == 100 ? headArrow.position : id == 101 ? tailArrow.position : dots[id].position;
            return game.cam.Cam.WorldToScreenPoint(w);
        }

        // ---------- Info ----------

        public void Refresh()
        {
            if (working == null) return;
            dnaText.text = budget.ToString();
            mirrorLabel.text = mirror ? "Mirror on" : "Mirror off";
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
                t.go.SetActive(!t.def.devOnly || MakerMode);
                t.bg.color = Cost(t.def) <= budget ? UiKit.ButtonBg : TooDear;
            }
            var s = FishStats.From(working);
            dietText.text = s.diet switch
            {
                Diet.Herbivore => "Eats seaweed (lots of stamina)",
                Diet.Carnivore => "Eats meat",
                Diet.Omnivore => "Eats seaweed and meat (more stamina)",
                _ => "Needs a mouth to eat",
            };
            dietText.color = s.diet == Diet.None ? WarnRed : UiKit.Ink;
            sightText.text = s.sight > 0f ? "Can see" : "Blind: add an eye to see";
            sightText.color = s.sight > 0f ? UiKit.Muted : WarnRed;
            bool blocked = !MakerMode && s.diet == Diet.None;
            doneBtn.GetComponent<Image>().color = blocked ? UiKit.ButtonBg : UiKit.Accent;
            doneBtn.GetComponentInChildren<Text>().color = blocked ? UiKit.Muted : UiKit.AccentInk;
            foreach (var (stat, fill, value) in meters)
            {
                float v, max;
                switch (stat)
                {
                    case "Speed": v = s.speed; max = 8f; break;
                    case "Turning": v = s.turn; max = 220f; break;
                    case "Bite": v = s.bite; max = 1.5f; break;
                    case "Sprint": v = (1f + s.dash) * (s.diet == Diet.Herbivore ? Spork.FishStage.FishPlayer.HerbivoreStamina : s.diet == Diet.Omnivore ? Spork.FishStage.FishPlayer.OmnivoreStamina : 1f); max = 2f * Spork.FishStage.FishPlayer.HerbivoreStamina; break;
                    default: v = s.ink; max = 1f; break;
                }
                UiKit.SetMeter(fill, v / max, 2f);
                value.text = stat == "Turning" ? Mathf.RoundToInt(v).ToString() : stat == "Ink" ? (v > 0f ? "Yes" : "No") : v.ToString("0.0");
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
            body.Tick(Time.deltaTime);
            body.Animate(Time.time);

            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) DropHeld();

            if (held != null)
            {
                if (ghostA != null)
                {
                    ghostA.gameObject.SetActive(onBody);
                    ghostB.gameObject.SetActive(false);
                    if (onBody)
                    {
                        var (a, r) = Settle(held.def, along, around);
                        var (pos, rot) = body.Mount(new FishPart { id = held.def.id, along = a, around = r });
                        ghostA.SetLocalPositionAndRotation(pos, rot);
                        ghostA.localScale = Vector3.one * held.scale;
                        if (mirror && held.def.mount == FishPartDef.Mount.Side && Mathf.Abs(r) > 0.5f)
                        {
                            var (pos2, rot2) = body.Mount(new FishPart { id = held.def.id, along = a, around = -r });
                            ghostB.SetLocalPositionAndRotation(pos2, rot2);
                            ghostB.localScale = Vector3.one * held.scale;
                            ghostB.gameObject.SetActive(true);
                        }
                    }
                }
                bool drop = held.dragging ? mouse.leftButton.wasReleasedThisFrame : mouse.leftButton.wasPressedThisFrame && !overUi;
                if (mouse.rightButton.wasPressedThisFrame) DropHeld();
                else if (drop) LetGo(onBody, along, around);
            }
            else if (dragHandle >= 0)
            {
                var delta = mp - lastMouse;
                if (dragHandle < 100)
                {
                    // Up the screen = fatter.
                    if (Mathf.Abs(delta.y) > 0.01f) Fatten(dragHandle, delta.y / Mathf.Max(200f, Screen.height * 0.45f));
                    infoText.text = "Drag up to make this part of the body fatter, down to make it thinner.";
                }
                else
                {
                    // How far along the fish the cursor has moved, in metres: past a section's worth, a section is added or taken off.
                    var t = body.transform;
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
                    infoText.text = "Spine: " + working.sections.Count + " sections (" + FishDesign.MinSections + " to " + FishDesign.MaxSections + "). Let go to keep it.";
                }
                if (!mouse.leftButton.isPressed) dragHandle = -1;
                PlaceHandles(dragHandle);
            }
            else
            {
                int handle = overUi || orbiting ? -1 : HandleAt(mp);
                var hover = handle < 0 && !overUi && !orbiting ? body.PartUnder(ray) : null;
                PlaceHandles(handle);
                if (handle >= 0)
                {
                    infoText.text = handle >= 100 ? "Drag the arrow to make your fish longer or shorter." : "Drag the dot up or down to make this part of the body fatter or thinner.";
                    if (mouse.leftButton.wasPressedThisFrame) { dragHandle = handle; dragStretch = 0f; }
                }
                else if (hover != null)
                {
                    var def = FishPartCatalog.Get(hover.id);
                    infoText.text = def.name + ": " + def.description + "  Drag to move, right-click to remove, scroll to resize.";
                    float scroll = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > 0.01f) Resize(hover, scroll > 0 ? 0.1f : -0.1f);
                    if (mouse.leftButton.wasPressedThisFrame)
                    {
                        // Pick it up: it comes off the fish (DNA back) and goes back on where you let go.
                        float scale = hover.scale;
                        RemovePart(hover);
                        Pick(def, true);
                        if (held != null) { held.moving = true; held.scale = scale; }
                    }
                    else if (mouse.rightButton.wasPressedThisFrame) RemovePart(hover);
                }
                else
                {
                    if (!orbiting && !overUi && Time.unscaledTime > warnUntil) infoText.text = Help;
                    if (mouse.leftButton.wasPressedThisFrame && !overUi) orbiting = true;
                    float scroll = mouse.scroll.ReadValue().y;
                    if (!overUi && Mathf.Abs(scroll) > 0.01f)
                    {
                        zoom = Mathf.Clamp(zoom * (scroll > 0 ? 0.9f : 1.1f), MinZoom, MaxZoom);
                        PlaceCamera();
                    }
                }
            }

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
    }
}

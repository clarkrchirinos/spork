using System;
using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Spork.UI
{
    /// Where you design your vehicles, boats and aircraft: a turntable in the creators' meadow. Your book of designs is at the top, the parts (and paint)
    /// at the left, what the vehicle is good at at the right. A part is clicked or dragged onto it; there it can be slid, turned
    /// round, made bigger, and dragged away. (Made after the gun maker, so that it is used the same way.)
    public class DesignMaker : MonoBehaviour
    {
        /// In the meadow, which has its own sky round it.
        public static readonly Vector3 StagePos = new Vector3(2600f, 40f, 0f);
        const float Table = 0.2f;
        /// 0 land vehicles, 1 boats, 2 aircraft, 3 the great ship: which book is open.
        public int kind { get; private set; }
        float Size => kind == 3 ? 0.36f : kind == 2 ? 0.44f : kind == 1 ? 0.42f : 0.5f;
        float Stands => kind == 1 ? Table + 0.27f : Table;
        public const string Help = "Drag a part onto it, or click the part. Drag the background to turn it round.", LastHelp = "Now press Done, and it is built by the harbor.", OnHelp = "Scroll to change its size, drag it away to take it off.",
            SlideHelp = "Drag to move it, scroll to change its size, drag it away to take it off.", BodyHelp = "Pick a body. Everything else moves over to it.", HullHelp = "Pick a hull. Everything else moves over to it.",
            PaintHelp = "Pick a color for the paint and one for the planks.", OffHelp = "Let go to take it off.", Locked = "You don't have this part yet. New parts are found in the wrecks of those who attack you, and in their lookouts.",
            NotHere = "This one hasn't come yet. It is on its way over the sea.";
        string NoPart => kind == 3 ? NotHere : Locked;

        class Tile { public int kind; public DesignPartDef def; public GameObject go; public Image back, padlock; }

        ModernWarGame game;
        public Canvas canvas;
        public VehicleBody body;
        /// Which design of the book it is, and the kind of parts that is open at the left (the last: paint).
        public int slot, folder;
        public static int Paint => DesignParts.Slots.Length;
        (PartSlot slot, string name)[] Slots => DesignParts.SlotsOf(kind);
        readonly Text[] barNames = new Text[6];
        GameObject cradle;
        Mesh cradleMesh;
        public Button doneButton, undoButton, randomButton;
        public InputField nameField;
        public readonly List<Button> bookButtons = new List<Button>(), folderButtons = new List<Button>();
        readonly List<Tile> tiles = new List<Tile>();
        readonly List<(Color color, Image ring, bool planks)> swatches = new List<(Color, Image, bool)>();
        readonly RectTransform[] bars = new RectTransform[6], changes = new RectTransform[6];
        readonly Image[] changeImages = new Image[6];
        Text numbers, tip, partName, partText;
        RectTransform tileBox, paintBox;
        Transform stage, ghost;
        Mesh tableMesh;
        Action done;
        DesignPartDef held, pointed;
        float heldFor, clock, pop, scrolledAt = -9f;
        DesignPart hover, grabbed;
        Vector3 grabAt;
        bool off, orbiting;
        public float yaw = 215f, pitch = 14f, zoom = 1f;
        readonly List<string> undo = new List<string>();
        static readonly Dictionary<string, Texture> pictures = new Dictionary<string, Texture>();
        readonly Dictionary<Mesh, (Vector3[] at, int[] tris)> shapes = new Dictionary<Mesh, (Vector3[], int[])>();

        public bool IsOpen { get; private set; }
        List<Design> Book => game.data.modern.Book(kind);
        public Design Design => Book[slot];
        public DesignPart Hover => hover;
        public DesignPart Grabbed => grabbed;
        public DesignPartDef Held => held;
        public string Tip => tip.text;
        public bool Open_(DesignPartDef d) => game.Has(d) && DesignParts.Offered(d);

        // ---------- The screen ----------

        static RectTransform At(Component c, Vector2 anchor, float x0, float y0, float x1, float y1) => ((RectTransform)c.transform).Place(anchor, anchor, new Vector2(x0, y0), new Vector2(x1, y1));
        static readonly Vector2 TopLeft = Vector2.up, TopRight = Vector2.one, TopMid = new Vector2(0.5f, 1f), BottomMid = new Vector2(0.5f, 0f);

        public void Init(ModernWarGame g)
        {
            game = g;
            stage = new GameObject("Vehicle maker stage").transform;
            stage.position = StagePos;
            CreatorMeadow.Build(stage, g.skinMaterial);
            var w = new Works();
            w.Of(Craft.Kind.Stone, new Color(0.56f, 0.5f, 0.47f)).Round(Vector3.down * 0.3f, 40, (0f, 1.85f), (0.36f, 1.8f), (0.4f, 1.7f));
            w.Of(Craft.Kind.Iron, new Color(0.92f, 0.68f, 0.28f)).Round(Vector3.up * 0.08f, 40, (0f, 1.66f), (0.05f, 1.66f), (0.07f, 1.6f));
            w.Of(Works.Cobbles, new Color(0.78f, 0.68f, 0.55f)).Round(Vector3.up * 0.1f, 40, (0f, 1.6f), (0.1f, 1.59f), (0.1f, 0f));
            var table = new GameObject("turntable");
            table.transform.SetParent(stage, false);
            table.AddComponent<MeshFilter>().sharedMesh = tableMesh = w.Build("turntable");
            table.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
            // Boats and the great ship lie on two wooden blocks.
            w = new Works();
            foreach (float z in new[] { -0.75f, 0.75f })
            {
                w.Of(Craft.Kind.Wood, new Color(0.62f, 0.42f, 0.26f)).Box(new Vector3(0f, 0f, z), 1.25f, 0.1f, 0.2f);
                foreach (float x in new[] { -1f, 1f }) w.Rod(new Vector3(x * 0.55f, 0.02f, z), new Vector3(x * 0.4f, 0.3f, z), 0.06f, 0.05f);
            }
            cradle = new GameObject("blocks");
            cradle.transform.SetParent(stage, false);
            cradle.transform.localPosition = Vector3.up * Table;
            cradle.AddComponent<MeshFilter>().sharedMesh = cradleMesh = w.Build("blocks");
            cradle.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
            body = new GameObject("vehicle").AddComponent<VehicleBody>();
            body.transform.SetParent(stage, false);
            canvas = UiKit.MakeCanvas(gameObject, 20);
            BuildScreen(canvas.transform);
            stage.gameObject.SetActive(false);
            canvas.enabled = false;
        }

        void BuildScreen(Transform root)
        {
            var book = UiKit.Box(root, "Book", UiKit.Panel, UiKit.Round);
            At(book, TopMid, -384f, -70f, 384f, -14f);
            for (int i = 0; i < Design.Book; i++)
            {
                int n = i;
                var b = UiKit.Btn(book.transform, "design " + i, "", 17, UiKit.ButtonBg, UiKit.Ink, () => Choose(n));
                At(b, new Vector2(0f, 0.5f), 8f + i * 126f, -20f, 8f + i * 126f + 120f, 20f);
                bookButtons.Add(b);
            }
            doneButton = UiKit.Btn(root, "Done", "Done", 26, UiKit.Accent, UiKit.AccentInk, Finish);
            At(doneButton, TopRight, -226f, -76f, -16f, -14f);
            undoButton = UiKit.Btn(root, "Undo", "Undo", 18, UiKit.ButtonBg, UiKit.Ink, Undo);
            At(undoButton, TopRight, -226f, -130f, -126f, -86f);
            randomButton = UiKit.Btn(root, "Surprise", "Surprise", 18, UiKit.ButtonBg, UiKit.Ink, Surprise);
            At(randomButton, TopRight, -120f, -130f, -16f, -86f);

            // The shelf.
            var shelf = UiKit.Box(root, "Shelf", UiKit.Panel, UiKit.Round);
            At(shelf, TopLeft, 16f, -678f, 436f, -86f);
            for (int i = 0; i <= Paint; i++)
            {
                int n = i;
                var b = UiKit.Btn(shelf.transform, "folder " + i, i == Paint ? "Paint" : DesignParts.Slots[i].name, 18, UiKit.ButtonBg, UiKit.Ink, () => OpenFolder(n));
                At(b, TopLeft, 14f, -14f - (i + 1) * 52f + 6f, 134f, -14f - i * 52f);
                folderButtons.Add(b);
            }
            tileBox = At(UiKit.Rect("tiles", shelf.transform), TopLeft, 144f, -580f, 408f, -12f);
            foreach (var (what, def) in Enumerable.Range(0, DesignParts.Kinds).SelectMany(k => DesignParts.AllOf(k).Select(d => (k, d))))
            {
                var d = def;
                int i = DesignParts.AllOf(what).Where(x => x.slot == d.slot).ToList().IndexOf(d);
                var back = UiKit.Box(tileBox, d.id, UiKit.Well, UiKit.Round);
                // (Seven weapons: four rows of two.)
                At(back, TopLeft, i % 2 * 134f, -(i / 2 + 1) * 112f + 7f, i % 2 * 134f + 128f, -(i / 2) * 112f);
                var pic = UiKit.Rect("picture", back.transform).Fill(4f).gameObject.AddComponent<RawImage>();
                pic.texture = Picture(what, d);
                pic.uvRect = new Rect(0f, 0.09f, 1f, 0.82f);
                pic.raycastTarget = false;
                var lockImage = UiKit.Box(back.transform, "Padlock", Color.white, UiKit.Padlock);
                lockImage.type = Image.Type.Simple;
                lockImage.raycastTarget = false;
                At(lockImage, new Vector2(1f, 0f), -38f, 5f, -5f, 38f);
                var trigger = back.gameObject.AddComponent<EventTrigger>();
                void On(EventTriggerType kind, Action a) { var e = new EventTrigger.Entry { eventID = kind }; e.callback.AddListener(_ => a()); trigger.triggers.Add(e); }
                On(EventTriggerType.PointerDown, () => Pick(d));
                On(EventTriggerType.PointerEnter, () => { pointed = d; Refresh(); });
                On(EventTriggerType.PointerExit, () => { if (pointed == d) { pointed = null; Refresh(); } });
                tiles.Add(new Tile { kind = what, def = d, go = back.gameObject, back = back, padlock = lockImage });
            }
            partName = UiKit.Label(tileBox, "", 19, UiKit.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
            partText = UiKit.Label(tileBox, "", 16, UiKit.Ink, TextAnchor.UpperLeft);
            At(partName, TopLeft, 4f, -478f, 264f, -452f);
            At(partText, TopLeft, 4f, -570f, 264f, -478f);
            partText.horizontalOverflow = HorizontalWrapMode.Wrap;

            paintBox = At(UiKit.Rect("paint", shelf.transform), TopLeft, 144f, -434f, 408f, -12f);
            for (int row = 0; row < 2; row++)
            {
                bool planks = row == 1;
                float y = -row * 212f;
                At(UiKit.Label(paintBox, planks ? "Planks" : "Paint", 19, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold), TopLeft, 4f, y - 28f, 260f, y);
                var colors = new[] { planks ? Design.Wood : game.Colour }.Concat(CreatureEditor.Swatches.Take(14)).ToArray();
                for (int i = 0; i < colors.Length; i++)
                {
                    var c = colors[i];
                    c.a = 1f;
                    var ring = UiKit.Box(paintBox, "swatch", Color.clear, UiKit.Circle);
                    ring.type = Image.Type.Simple;
                    At(ring, TopLeft, i % 5 * 52f, y - 84f - i / 5 * 54f, i % 5 * 52f + 50f, y - 34f - i / 5 * 54f);
                    var dot = UiKit.Btn(ring.transform, "color", "", 12, c, c, () => PaintIt(c, planks), UiKit.Circle);
                    ((RectTransform)dot.transform).Fill(5f);
                    swatches.Add((c, ring, planks));
                }
            }

            // What it is called, and what it is good at.
            var card = UiKit.Box(root, "Good at", UiKit.Panel, UiKit.Round);
            At(card, new Vector2(1f, 0.5f), -286f, -206f, -16f, 166f);
            var plate = At(UiKit.Rect("name", card.transform), TopLeft, 14f, -56f, 256f, -14f);
            nameField = CellEditor.MakeInput(plate, 21);
            nameField.characterLimit = 14;
            nameField.onValueChanged.AddListener(v => { if (!IsOpen) return; Design.name = v; bookButtons[slot].GetComponentInChildren<Text>().text = v; });
            for (int i = 0; i < 6; i++)
            {
                float y = -68f - i * 34f;
                At(barNames[i] = UiKit.Label(card.transform, "", 17, UiKit.Ink), TopLeft, 18f, y - 28f, 104f, y);
                var well = UiKit.Box(card.transform, "bar", UiKit.Well, UiKit.Round);
                At(well, TopLeft, 106f, y - 22f, 254f, y - 6f);
                var change = UiKit.Box(well.transform, "change", Color.white, UiKit.Round);
                var fill = UiKit.Box(well.transform, "fill", i == 5 ? UiKit.Accent : UiKit.FillColor, UiKit.Round);
                foreach (var g in new[] { well, change, fill }) { g.raycastTarget = false; g.pixelsPerUnitMultiplier = 3f; }
                (bars[i], changes[i], changeImages[i]) = (fill.rectTransform, change.rectTransform, change);
            }
            numbers = UiKit.Label(card.transform, "", 16, UiKit.Muted, TextAnchor.UpperLeft);
            numbers.horizontalOverflow = HorizontalWrapMode.Wrap;
            At(numbers, TopLeft, 18f, -362f, 258f, -282f);

            var line = UiKit.Box(root, "Tip", UiKit.Panel, UiKit.Round);
            At(line, BottomMid, -430f, 14f, 430f, 60f);
            line.raycastTarget = false;
            tip = UiKit.Label(line.transform, Help, 18, UiKit.Ink, TextAnchor.MiddleCenter);
            foreach (var b in root.GetComponentsInChildren<Button>(true)) b.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        /// A picture of a part, taken the first time it is needed.
        Texture Picture(int of, DesignPartDef def) => pictures.TryGetValue(def.id, out var made) && made != null ? made : pictures[def.id] = Photo(of, def, 176);

        RenderTexture Photo(int of, DesignPartDef def, int size)
        {
            var d = new Design { kind = of, main = game.Colour, body = of == 0 ? 1 : 0 };
            d.Put(def.id, def.slot == PartSlot.Charm ? 0.5f : -1f, def.slot == PartSlot.Charm ? 0f : 30f);
            var v = new GameObject("part picture").AddComponent<VehicleBody>();
            v.transform.position = StagePos + new Vector3(0f, 400f, 0f);
            v.Build(d, true);
            if (def.slot != PartSlot.Body) v.hull.GetComponent<MeshRenderer>().enabled = false;
            // (Of the great ship's engine one is enough: they hang far apart.)
            if (of == 3 && def.slot == PartSlot.Moves) for (int i = 0; i < v.models.Count - 1; i++) foreach (var r in v.models[i].model.GetComponentsInChildren<Renderer>()) r.enabled = false;
            var box = new Bounds();
            bool any = false;
            foreach (var r in v.GetComponentsInChildren<Renderer>()) { if (!r.enabled) continue; if (any) box.Encapsulate(r.bounds); else box = r.bounds; any = true; }
            var cam = new GameObject("part camera").AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(0.1f, box.extents.magnitude * (def.slot == PartSlot.Body || def.slot == PartSlot.Moves || def.slot == PartSlot.Armour ? 0.74f : 0.86f));
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 30f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.8f, 0.7f, 0.56f);
            cam.transform.rotation = def.id == "ship-fans" ? Quaternion.Euler(52f, 188f, 0f) : Quaternion.Euler(18f, 222f, 0f);
            cam.transform.position = box.center - cam.transform.forward * 12f;
            var tex = new RenderTexture(size, size, 24) { name = "vehicle part " + def.id, antiAliasing = 4, hideFlags = HideFlags.DontSave };
            cam.targetTexture = tex;
            cam.Render();
            cam.targetTexture = null;
            CellAssets.Kill(cam.gameObject);
            v.gameObject.SetActive(false);
            CellAssets.Kill(v.gameObject);
            return tex;
        }

        // ---------- Opening and leaving ----------

        public void Open(int which, Action whenDone, int of = 0)
        {
            done = whenDone;
            kind = of;
            for (int i = 0; i < Paint; i++)
            {
                folderButtons[i].gameObject.SetActive(i < Slots.Length);
                if (i < Slots.Length) folderButtons[i].GetComponentInChildren<Text>().text = Slots[i].name;
            }
            // (There is only one great ship, and it costs nothing.)
            At(folderButtons[Paint], TopLeft, 14f, -14f - (Slots.Length + 1) * 52f + 6f, 134f, -14f - Slots.Length * 52f);
            bookButtons[0].transform.parent.gameObject.SetActive(kind != 3);
            for (int i = 0; i < 6; i++) barNames[i].text = DesignNumbers.BarNames(kind)[i];
            bars[5].parent.gameObject.SetActive(kind != 3);
            cradle.SetActive(kind == 1 || kind == 3);
            cradle.transform.localScale = kind == 3 ? new Vector3(0.9f, 0.86f, 0.62f) : Vector3.one;
            body.transform.localPosition = Vector3.up * Stands;
            stage.gameObject.SetActive(true);
            canvas.enabled = true;
            (yaw, pitch, zoom) = (215f, 14f, 1f);
            held = pointed = null;
            hover = grabbed = null;
            folder = 0;
            IsOpen = true;
            Choose(which);
            Step(0f);
        }

        /// Your very first vehicle is designed here: it has to work before you can go on.
        public bool First { get; private set; }
        RectTransform firstCard;

        public void OpenFirst(Action whenDone)
        {
            Open(0, whenDone);
            First = true;
            if (firstCard == null)
            {
                var box = UiKit.Box(canvas.transform, "First vehicle", new Color(0.1f, 0.05f, 0.08f, 0.8f), UiKit.Round);
                box.raycastTarget = false;
                firstCard = At(box, TopMid, -205f, -178f, 330f, -82f);
                var big = UiKit.Label(firstCard, "Your first vehicle!", 24, UiKit.Accent, TextAnchor.MiddleCenter, FontStyle.Bold);
                big.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(8f, -42f), new Vector2(-8f, -8f));
                var small = UiKit.Label(firstCard, "Change it until you like it. Then press <b>Done</b>, and it drives out into your city.", 17, UiKit.Ink, TextAnchor.MiddleCenter);
                small.supportRichText = true;
                small.rectTransform.Place(Vector2.up, Vector2.one, new Vector2(16f, -90f), new Vector2(-16f, -42f));
                foreach (var t in new[] { big, small }) t.raycastTarget = false;
            }
            firstCard.gameObject.SetActive(true);
        }

        public void Finish()
        {
            if (!IsOpen || First && Design.Missing() != null) return;
            First = false;
            if (firstCard != null) firstCard.gameObject.SetActive(false);
            LetGo();
            foreach (var d in Book) if (string.IsNullOrWhiteSpace(d.name)) d.name = Design.Name(new System.Random(Book.IndexOf(d) + 7));
            IsOpen = false;
            stage.gameObject.SetActive(false);
            canvas.enabled = false;
            done?.Invoke();
        }

        /// Another page of the book. (Behind the last one is an empty one.)
        public void Choose(int i)
        {
            LetGo();
            if (i >= Book.Count) { i = Book.Count; Book.Add(Design.Plain(kind, game.Colour)); Book[i].name = Design.Name(new System.Random(i * 31 + game.data.map)); }
            slot = i;
            undo.Clear();
            Rebuild();
        }

        public void OpenFolder(int n) { folder = n; pointed = null; Refresh(); }

        // ---------- Changing it ----------

        void Remember() { undo.Add(JsonUtility.ToJson(Design)); if (undo.Count > 60) undo.RemoveAt(0); }

        public void Undo()
        {
            if (undo.Count == 0) return;
            LetGo();
            Book[slot] = JsonUtility.FromJson<Design>(undo[undo.Count - 1]);
            undo.RemoveAt(undo.Count - 1);
            Rebuild();
        }

        public bool Put(DesignPartDef d, float along = -1f, float turn = 34f)
        {
            if (!Open_(d)) return false;
            Remember();
            Design.Put(d.id, along, turn);
            game.sounds.War("Part", game.cam.transform.position, 0.6f, 0.05f);
            Rebuild();
            return true;
        }

        public void TakeOff(DesignPart p)
        {
            if (!Design.parts.Contains(p)) return;
            Remember();
            Design.parts.Remove(p);
            Rebuild();
        }

        public void PaintIt(Color c, bool planks)
        {
            Remember();
            if (planks) Design.second = c; else Design.main = c;
            Rebuild();
        }

        /// One of any parts you have, in any colours.
        public void Surprise()
        {
            LetGo();
            Remember();
            var dice = new System.Random(UnityEngine.Random.Range(0, 1 << 30));
            Color Any() { var c = CreatureEditor.Swatches[dice.Next(14)]; c.a = 1f; return c; }
            string name = Design.name;
            var paint = dice.Next(2) == 0 ? game.Colour : Any();
            var d = Design.SurpriseOf(kind, dice, Open_, paint);
            if (dice.Next(3) == 0) d.second = Any();
            d.name = name;
            Book[slot] = d;
            Rebuild();
        }

        void Rebuild()
        {
            hover = null;
            pop = 1f;
            Shape_();
            Refresh();
        }

        void Shape_()
        {
            shapes.Clear();
            body.Build(Design, true);
            body.transform.localScale = Vector3.one * Size;
        }

        void Refresh()
        {
            var d = Design;
            var n = d.Numbers();
            for (int i = 0; i < bookButtons.Count; i++)
            {
                bookButtons[i].gameObject.SetActive(i <= Book.Count);
                bookButtons[i].image.color = i == slot ? UiKit.Accent : UiKit.ButtonBg;
                var t = bookButtons[i].GetComponentInChildren<Text>();
                t.text = i < Book.Count ? Book[i].name : "+ New";
                t.color = i == slot ? UiKit.AccentInk : UiKit.Ink;
            }
            if (nameField.text != d.name) nameField.SetTextWithoutNotify(d.name);
            for (int i = 0; i <= Paint; i++)
            {
                folderButtons[i].image.color = i == folder ? UiKit.Accent : UiKit.ButtonBg;
                folderButtons[i].GetComponentInChildren<Text>().color = i == folder ? UiKit.AccentInk : UiKit.Ink;
            }
            tileBox.gameObject.SetActive(folder != Paint);
            paintBox.gameObject.SetActive(folder == Paint);
            foreach (var t in tiles)
            {
                t.go.SetActive(folder != Paint && t.kind == kind && t.def.slot == Slots[folder].slot);
                t.back.color = (t.def.slot == PartSlot.Body ? d.Body == t.def : d.parts.Exists(p => p.id == t.def.id)) ? UiKit.Accent : UiKit.Well;
                t.padlock.gameObject.SetActive(!Open_(t.def));
            }
            foreach (var (c, ring, planks) in swatches) ring.color = Same(c, planks ? d.second : d.main) ? UiKit.Ink : Color.clear;
            undoButton.interactable = undo.Count > 0;

            var about = pointed ?? hover?.Def ?? (folder == Paint ? null : Slots[folder].slot == PartSlot.Body ? d.Body : d.In(Slots[folder].slot)?.Def);
            partName.text = about == null ? "" : about.name;
            partText.text = about == null ? "" : Open_(about) ? about.about : NoPart;

            // With the part under the cursor: how the bars would change.
            var next = n;
            if (pointed != null && Open_(pointed)) { var with = d.Clone(); with.Put(pointed.id); next = with.Numbers(); }
            for (int i = 0; i < 6; i++)
            {
                float a = n.Bar(i), b = next.Bar(i);
                bool more = b > a + 0.004f, less = b < a - 0.004f;
                UiKit.SetMeter(bars[i], Mathf.Min(a, b), 2f);
                UiKit.SetMeter(changes[i], more || less ? Mathf.Max(a, b) : 0f, 2f);
                // (Only of the build time a longer bar is a worse one.)
                changeImages[i].color = more != (i == 5) ? new Color(0.85f, 1f, 0.7f) : new Color(0.95f, 0.35f, 0.25f);
            }
            if (kind == 3)
            {
                string far = next.reach < 5f ? "It gets to the moon and back." : next.reach < 8f ? "It gets to the next planets." : next.reach < 11f ? "It gets to the last planet of all." : "It gets to other stars.";
                numbers.text = $"{far}\nRoom for {next.carries} friends.";
                return;
            }
            string goes = kind == 2 ? d.Hangs ? "It can hang still in the air." : next.climb < 0.45f ? "It goes round in wide bends." : next.climb < 0.75f ? "It turns well." : "It turns like a bird." : kind == 1 ? next.carries == 0 ? "Carries nobody." : next.carries == 1 ? "Carries one land vehicle." : $"Carries {next.carries} land vehicles." : next.Grade == 0 ? "Drives on gentle slopes only." : next.Grade == 1 ? "Gets over hills." : "Gets up almost anything.";
            string does = next.arm == Arm.None ? "It has no weapon." : next.Kind ? "Sends enemies home, breaks nothing." : next.arm == Arm.Smoke ? "Hides everybody near it." : next.arm == Arm.Net ? "Slows whoever it hits." : "";
            numbers.text = $"{next.price} shells.  {goes}\n{does}";
        }

        static bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f;

        // ---------- The mouse ----------

        void Pick(DesignPartDef d)
        {
            if (!Open_(d) || held != null || grabbed != null) return;
            held = d;
            heldFor = 0f;
        }

        void LetGo()
        {
            held = null;
            grabbed = null;
            off = orbiting = false;
            if (ghost != null) { ghost.gameObject.SetActive(false); CellAssets.Kill(ghost.gameObject); ghost = null; }
        }

        /// Where on the hull the cursor is: how far forward and how far round. near: is it close to the vehicle at all?
        bool OnHull(Ray ray, out float t, out float round, out Vector3 at)
        {
            var o = body.transform.InverseTransformPoint(ray.origin);
            var d = body.transform.InverseTransformVector(ray.direction).normalized;
            float least = float.MaxValue;
            (t, round, at) = (0.5f, 0f, Vector3.zero);
            for (int i = 0; i <= 36; i++)
                for (int k = -18; k < 18; k++)
                {
                    float u = i / 36f, a = k * 10f;
                    var p = body.shape.On(u, a);
                    float along = Vector3.Dot(p - o, d), far = (o + d * along - p).magnitude;
                    // (The side that is turned to you.)
                    float score = Mathf.Max(far, 0.09f) + along * 0.12f;
                    if (score < least) (least, t, round, at) = (score, u, a, p);
                }
            float gap = Vector3.Cross(d, at - o).magnitude;
            // (A balloon belongs to it, too.)
            return gap < 0.55f || Design.Hangs && Hit(body.hull, ray) < float.MaxValue;
        }

        /// The part under the cursor. (Not one behind the hull.)
        DesignPart Under(Ray ray)
        {
            DesignPart best = null;
            float least = Hit(body.hull, ray);
            foreach (var (part, model) in body.models) { float far = Hit(model, ray); if (far < least) (least, best) = (far, part); }
            return best;
        }

        float Hit(Transform model, Ray ray)
        {
            var mesh = model.GetComponent<MeshFilter>().sharedMesh;
            var o = model.InverseTransformPoint(ray.origin);
            var d = model.InverseTransformVector(ray.direction);
            if (!mesh.bounds.IntersectRay(new Ray(o, d))) return float.MaxValue;
            if (!shapes.TryGetValue(mesh, out var s)) shapes[mesh] = s = (mesh.vertices, mesh.triangles);
            float least = float.MaxValue;
            for (int i = 0; i < s.tris.Length; i += 3)
            {
                Vector3 a = s.at[s.tris[i]], e = s.at[s.tris[i + 1]] - a, f = s.at[s.tris[i + 2]] - a, h = Vector3.Cross(d, f);
                float det = Vector3.Dot(e, h);
                if (Mathf.Abs(det) < 1e-9f) continue;
                var q = o - a;
                float u = Vector3.Dot(q, h) / det;
                if (u < 0f || u > 1f) continue;
                var c = Vector3.Cross(q, e);
                float v = Vector3.Dot(d, c) / det;
                if (v < 0f || u + v > 1f) continue;
                float t = Vector3.Dot(f, c) / det;
                if (t > 0f && t < least) least = t;
            }
            return least;
        }

        static float AlongAt(PartSlot s, float t) => s == PartSlot.Weapon ? Mathf.InverseLerp(0.1f, 0.9f, t) : Mathf.InverseLerp(0.07f, 0.93f, t);
        /// (Nearly on top is on top; both sides are the same.)
        static float TurnAt(float round) => Mathf.Abs(round) < 12f ? 0f : Mathf.Min(Mathf.Abs(round), 165f);

        /// One moment of the mouse: where it is, whether it is on a panel, its button and its wheel.
        public void Mouse(Vector2 at, bool overUi, bool pressed, bool down, float wheel, Vector2 moved, float dt)
        {
            var ray = game.cam.ScreenPointToRay(at);
            if (held != null)
            {
                heldFor += dt;
                bool near = OnHull(ray, out float t, out float round, out var p) && !overUi;
                if (!down)
                {
                    // (A click puts it on as well.)
                    var d = held;
                    bool click = overUi && heldFor < 0.35f;
                    LetGo();
                    if (near) Put(d, DesignParts.Slides(d.slot) ? AlongAt(d.slot, t) : -1f, TurnAt(round)); else if (click) Put(d);
                    return;
                }
                if (ghost == null)
                {
                    ghost = new GameObject("held").transform;
                    ghost.SetParent(stage, false);
                    var pic = new Design { kind = kind, main = Design.main, second = Design.second, body = held.slot == PartSlot.Body ? 0 : Design.body };
                    pic.Put(held.id, 0.5f, 0f);
                    var v = ghost.gameObject.AddComponent<VehicleBody>();
                    v.Build(pic, true);
                    if (held.slot != PartSlot.Body) v.hull.GetComponent<MeshRenderer>().enabled = false;
                    ghost.localScale = Vector3.one * Size * (held.slot == PartSlot.Body ? 0.6f : 1f);
                }
                ghost.gameObject.SetActive(!overUi);
                // (Its middle is at the cursor, or on the hull.)
                var middle = Vector3.zero;
                int many = 0;
                foreach (var r in ghost.GetComponentsInChildren<Renderer>()) if (r.enabled) { middle += r.bounds.center; many++; }
                float off_ = Vector3.Dot(body.transform.TransformPoint(Vector3.up) - ray.origin, game.cam.transform.forward) / Vector3.Dot(ray.direction, game.cam.transform.forward);
                var want = near ? body.transform.TransformPoint(p) : ray.GetPoint(off_);
                if (many > 0) ghost.position += want - middle / many;
                return;
            }
            if (grabbed != null)
            {
                bool near = OnHull(ray, out float t, out float round, out var p) && !overUi;
                if (!down)
                {
                    var g = grabbed;
                    bool gone = off;
                    LetGo();
                    if (gone) { Design.parts.Remove(g); Rebuild(); } else Refresh();
                    return;
                }
                bool was = off;
                off = !near;
                var s = grabbed.Def.slot;
                float along = grabbed.along, turn = grabbed.turn;
                if (!off && DesignParts.Slides(s)) grabbed.along = AlongAt(s, t);
                if (!off && DesignParts.Turns(s)) grabbed.turn = TurnAt(round);
                if (Mathf.Abs(along - grabbed.along) > 0.004f || Mathf.Abs(turn - grabbed.turn) > 1f || was != off) Shape_(); else (grabbed.along, grabbed.turn) = (along, turn);
                hover = grabbed;
                if (off)
                {
                    // It hangs on the cursor.
                    float far = Vector3.Dot(grabAt - ray.origin, game.cam.transform.forward) / Vector3.Dot(ray.direction, game.cam.transform.forward);
                    var by = ray.GetPoint(far) - grabAt;
                    Shape_();
                    foreach (var (part, model) in body.models) if (part == grabbed) model.position += by;
                }
                return;
            }
            var under = overUi || orbiting ? null : Under(ray);
            if (under != hover) { hover = under; Refresh(); }
            if (pressed && hover != null)
            {
                Remember();
                grabbed = hover;
                grabAt = OnHull(ray, out _, out _, out var p) ? body.transform.TransformPoint(p) : body.transform.TransformPoint(Vector3.up);
                folder = Array.FindIndex(Slots, s => s.slot == grabbed.Def.slot);
                Refresh();
                return;
            }
            if (pressed && !overUi) orbiting = true;
            if (!down) orbiting = false;
            if (orbiting) { yaw += moved.x * 0.3f; pitch = Mathf.Clamp(pitch - moved.y * 0.2f, 2f, 65f); }
            if (Mathf.Abs(wheel) < 0.01f || overUi) return;
            if (hover == null) { zoom = Mathf.Clamp(zoom * (wheel > 0f ? 0.93f : 1.075f), 0.55f, 1.6f); return; }
            // (One run of scrolling is one step to undo.)
            if (clock - scrolledAt > 0.8f) Remember();
            scrolledAt = clock;
            var sized = hover;
            sized.size = Mathf.Clamp(sized.size * (wheel > 0f ? 1.05f : 0.952f), Design.Small, Design.Big);
            Shape_();
            Refresh();
        }

        // ---------- Every moment ----------

        public void Step(float dt)
        {
            clock += dt;
            pop = Mathf.MoveTowards(pop, 0f, dt * 3.2f);
            // It gives a little when something is put on it.
            float squash = Mathf.Sin(pop * Mathf.PI * 2f) * 0.05f * pop;
            body.transform.localScale = new Vector3(1f + squash, 1f - squash, 1f + squash) * Size;
            var arms = Design.In(PartSlot.Weapon);
            foreach (var (part, model) in body.models)
            {
                bool own = model == body.weapon;
                float glow = part == hover && grabbed == null ? (own || part.Def.slot == PartSlot.Moves ? 0.05f : 0.012f) * (1f + 0.4f * Mathf.Sin(clock * 6f)) : 0f;
                model.localScale = Vector3.one * (own ? arms.size : 1f) * (1f + glow);
            }
            // The whole vehicle fits between the shelf and the card, whatever the shape of the window.
            float half = Mathf.Tan(20f * Mathf.Deg2Rad), shape = Mathf.Max(0.5f, game.cam.aspect), wide = Mathf.Max(900f, ((RectTransform)canvas.transform).rect.width);
            float left = 448f / wide, right = 1f - 298f / wide;
            var whole = body.Size / body.Scale * Size;
            float seen = Mathf.Max(3f, Mathf.Max(whole.z, whole.x) * 2f + 0.3f), high = Mathf.Max(1.9f, whole.y + 0.5f);
            float far = Mathf.Max(seen * 1.12f / (2f * half * shape * (right - left)), high * 1.5f / (2f * half)) * zoom + 0.8f;
            var turn = Quaternion.Euler(pitch, yaw, 0f);
            var middle = StagePos + Vector3.up * (Stands + Mathf.Max(0.75f, whole.y * 0.42f)) - turn * Vector3.right * (left + right - 1f) * half * shape * far;
            var eye = middle - turn * Vector3.forward * far;
            eye.y = Mathf.Max(eye.y, StagePos.y + 0.35f);
            game.cam.transform.SetPositionAndRotation(eye, turn);
            game.cam.fieldOfView = 40f;

            var on = grabbed ?? hover;
            tip.text = grabbed != null && off ? OffHelp : on != null ? DesignParts.Slides(on.Def.slot) ? SlideHelp : OnHelp : pointed != null && !Open_(pointed) ? NoPart
                : Design.Missing() is string need ? $"It still needs {need}." : folder == Paint ? PaintHelp : Slots[folder].slot == PartSlot.Body ? kind == 3 ? HullHelp : BodyHelp : kind == 3 ? LastHelp : Help;
            tip.color = on == null && Design.Missing() != null ? UiKit.Accent : UiKit.Ink;
        }

        void Update()
        {
            if (!IsOpen) return;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            var kb = Keyboard.current;
            if (kb != null && !nameField.isFocused && (kb.ctrlKey.isPressed || kb.leftCommandKey.isPressed) && kb.zKey.wasPressedThisFrame && held == null && grabbed == null) Undo();
            if (mouse == null) return;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            Mouse(mouse.position.ReadValue(), overUi, mouse.leftButton.wasPressedThisFrame, mouse.leftButton.isPressed, mouse.scroll.ReadValue().y, mouse.delta.ReadValue(), Time.unscaledDeltaTime);
        }

        void OnDestroy() { if (tableMesh != null) CellAssets.Kill(tableMesh); if (cradleMesh != null) CellAssets.Kill(cradleMesh); }
    }
}

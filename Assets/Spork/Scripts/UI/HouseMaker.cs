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
    /// Where you design your buildings: used the same way as the maker for vehicles. Rooms are put on the ground or on top of each other,
    /// everything else goes onto a room. The page that is open when you leave is what is built from then on; the first page is
    /// the usual look, which stays as it is.
    public class HouseMaker : MonoBehaviour
    {
        /// In the meadow, beside the place where the vehicles are made.
        public static readonly Vector3 StagePos = new Vector3(2600f, 40f, 900f);
        const float Table = 0.2f, Wide = 1.62f;
        public const string Help = "Drag a part onto it, or click the part. Drag the background to turn it round.", OnHelp = "Drag to move it, scroll to change its size, drag it away to take it off.",
            RoomHelp = "Drag to move it (also on top of another room), click to turn it, scroll to change its size, drag it away to take it off.", OffHelp = "Let go to take it off.",
            PaintHelp = "Pick a color for the roofs, one for the wood and one for the walls.", Locked = "You don't have this part yet. Cities you win show you how their houses are built.",
            UsualHelp = "This is the usual look, and it stays as it is. Press a page beside it, or + New, to make your own.";

        class Tile { public HousePartDef def; public GameObject go; public Image back, padlock; }

        ModernWarGame game;
        public Canvas canvas;
        public CityKind kind { get; private set; }
        /// Which page is open (0: the usual look), and which shelf (the last: paint).
        public int slot, folder;
        public static int Paint => HouseParts.Slots.Length;
        HouseBook book;
        public Button doneButton, undoButton, randomButton;
        public InputField nameField;
        public readonly List<Button> bookButtons = new List<Button>(), folderButtons = new List<Button>();
        readonly List<Tile> tiles = new List<Tile>();
        readonly List<(Color color, Image ring, int what)> swatches = new List<(Color, Image, int)>();
        readonly RectTransform[] bars = new RectTransform[4], changes = new RectTransform[4];
        readonly Image[] changeImages = new Image[4];
        Text numbers, tip, title, partName, partText;
        RectTransform tileBox, paintBox;
        RawImage inHand;
        Transform stage, model;
        readonly List<(Transform t, Mesh mesh)> shown = new List<(Transform, Mesh)>();
        Mesh tableMesh;
        Action done;
        HousePartDef held, pointed;
        float heldFor, clock, pop, scrolledAt = -9f;
        /// The part under the mouse, and the one that is being dragged (-1: none).
        int hover = -1, grabbed = -1;
        HouseDesign before;
        Vector2 pressedAt;
        bool moved, off, orbiting;
        string refused;
        public float yaw = 205f, pitch = 16f, zoom = 1f;
        readonly List<string> undo = new List<string>();
        static readonly Dictionary<string, Texture> pictures = new Dictionary<string, Texture>();
        readonly Dictionary<Mesh, (Vector3[] at, int[] tris)> shapes = new Dictionary<Mesh, (Vector3[], int[])>();

        public bool IsOpen { get; private set; }
        /// The page that is open; null: the usual one.
        public HouseDesign Design => slot > 0 ? book.pages[slot - 1] : null;
        public string Tip => tip.text;
        public HousePart Hover => Design != null && hover >= 0 && hover < Design.parts.Count ? Design.parts[hover] : null;
        float Unit => HouseDesign.Unit(kind);
        float Size => Wide / CityBuildings.Of(kind).radius;

        // ---------- The screen ----------

        static RectTransform At(Component c, Vector2 anchor, float x0, float y0, float x1, float y1) => ((RectTransform)c.transform).Place(anchor, anchor, new Vector2(x0, y0), new Vector2(x1, y1));
        static readonly Vector2 TopLeft = Vector2.up, TopRight = Vector2.one, TopMid = new Vector2(0.5f, 1f), BottomMid = new Vector2(0.5f, 0f);

        public void Init(ModernWarGame g)
        {
            game = g;
            stage = new GameObject("Building maker stage").transform;
            stage.position = StagePos;
            CreatorMeadow.Build(stage, g.skinMaterial);
            var w = new Works();
            w.Of(Craft.Kind.Stone, new Color(0.56f, 0.5f, 0.47f)).Round(Vector3.down * 0.3f, 40, (0f, 1.95f), (0.36f, 1.9f), (0.4f, 1.8f));
            w.Of(Craft.Kind.Iron, new Color(0.92f, 0.68f, 0.28f)).Round(Vector3.up * 0.08f, 40, (0f, 1.76f), (0.05f, 1.76f), (0.07f, 1.7f));
            w.Of(Works.Cobbles, new Color(0.78f, 0.68f, 0.55f)).Round(Vector3.up * 0.1f, 40, (0f, 1.7f), (0.1f, 1.69f), (0.1f, 0f));
            var table = new GameObject("turntable");
            table.transform.SetParent(stage, false);
            table.AddComponent<MeshFilter>().sharedMesh = tableMesh = w.Build("turntable");
            table.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
            model = new GameObject("building").transform;
            model.SetParent(stage, false);
            model.localPosition = Vector3.up * Table;
            canvas = UiKit.MakeCanvas(gameObject, 20);
            BuildScreen(canvas.transform);
            stage.gameObject.SetActive(false);
            canvas.enabled = false;
        }

        void BuildScreen(Transform root)
        {
            var top = UiKit.Box(root, "Book", UiKit.Panel, UiKit.Round);
            At(top, TopMid, -384f, -70f, 384f, -14f);
            for (int i = 0; i < HouseDesign.Book; i++)
            {
                int n = i;
                var b = UiKit.Btn(top.transform, "design " + i, "", 17, UiKit.ButtonBg, UiKit.Ink, () => Choose(n));
                At(b, new Vector2(0f, 0.5f), 8f + i * 126f, -20f, 8f + i * 126f + 120f, 20f);
                bookButtons.Add(b);
            }
            title = UiKit.Label(root, "", 18, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            title.raycastTarget = false;
            At(title, TopMid, -384f, -100f, 384f, -72f);
            title.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.6f);
            doneButton = UiKit.Btn(root, "Done", "Done", 26, UiKit.Accent, UiKit.AccentInk, Finish);
            At(doneButton, TopRight, -226f, -76f, -16f, -14f);
            undoButton = UiKit.Btn(root, "Undo", "Undo", 18, UiKit.ButtonBg, UiKit.Ink, Undo);
            At(undoButton, TopRight, -226f, -130f, -126f, -86f);
            randomButton = UiKit.Btn(root, "Surprise", "Surprise", 18, UiKit.ButtonBg, UiKit.Ink, Surprise);
            At(randomButton, TopRight, -120f, -130f, -16f, -86f);

            var shelf = UiKit.Box(root, "Shelf", UiKit.Panel, UiKit.Round);
            At(shelf, TopLeft, 16f, -678f, 436f, -86f);
            for (int i = 0; i <= Paint; i++)
            {
                int n = i;
                var b = UiKit.Btn(shelf.transform, "folder " + i, i == Paint ? "Paint" : HouseParts.Slots[i].name, 18, UiKit.ButtonBg, UiKit.Ink, () => OpenFolder(n));
                At(b, TopLeft, 14f, -14f - (i + 1) * 52f + 6f, 134f, -14f - i * 52f);
                folderButtons.Add(b);
            }
            tileBox = At(UiKit.Rect("tiles", shelf.transform), TopLeft, 144f, -580f, 408f, -12f);
            foreach (var def in HouseParts.All)
            {
                var d = def;
                int i = HouseParts.All.Where(x => x.slot == d.slot).ToList().IndexOf(d);
                var back = UiKit.Box(tileBox, d.id, UiKit.Well, UiKit.Round);
                At(back, TopLeft, i % 2 * 134f, -(i / 2 + 1) * 112f + 7f, i % 2 * 134f + 128f, -(i / 2) * 112f);
                var pic = UiKit.Rect("picture", back.transform).Fill(4f).gameObject.AddComponent<RawImage>();
                pic.texture = Picture(d);
                pic.uvRect = new Rect(0f, 0.09f, 1f, 0.82f);
                pic.raycastTarget = false;
                var lockImage = UiKit.Box(back.transform, "Padlock", Color.white, UiKit.Padlock);
                lockImage.type = Image.Type.Simple;
                lockImage.raycastTarget = false;
                At(lockImage, new Vector2(1f, 0f), -38f, 5f, -5f, 38f);
                var trigger = back.gameObject.AddComponent<EventTrigger>();
                void On(EventTriggerType what, Action a) { var e = new EventTrigger.Entry { eventID = what }; e.callback.AddListener(_ => a()); trigger.triggers.Add(e); }
                On(EventTriggerType.PointerDown, () => Pick(d));
                On(EventTriggerType.PointerEnter, () => { pointed = d; Refresh(); });
                On(EventTriggerType.PointerExit, () => { if (pointed == d) { pointed = null; Refresh(); } });
                tiles.Add(new Tile { def = d, go = back.gameObject, back = back, padlock = lockImage });
            }
            partName = UiKit.Label(tileBox, "", 19, UiKit.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
            partText = UiKit.Label(tileBox, "", 16, UiKit.Ink, TextAnchor.UpperLeft);
            At(partName, TopLeft, 4f, -478f, 264f, -452f);
            At(partText, TopLeft, 4f, -570f, 264f, -478f);
            partText.horizontalOverflow = HorizontalWrapMode.Wrap;

            paintBox = At(UiKit.Rect("paint", shelf.transform), TopLeft, 144f, -580f, 408f, -12f);
            var usual = CityBuildings.Colours.Of(game.Colour);
            for (int row = 0; row < 3; row++)
            {
                int what = row;
                float y = -row * 190f;
                At(UiKit.Label(paintBox, row == 0 ? "Roofs" : row == 1 ? "Wood" : "Walls", 19, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold), TopLeft, 4f, y - 28f, 260f, y);
                var colors = new[] { row == 0 ? usual.main : row == 1 ? usual.second : usual.walls }.Concat(CreatureEditor.Swatches.Take(14).Select(s => what == 2 ? Color.Lerp(s, new Color(0.97f, 0.92f, 0.8f), 0.55f) : s)).ToArray();
                for (int i = 0; i < colors.Length; i++)
                {
                    var c = colors[i];
                    c.a = 1f;
                    var ring = UiKit.Box(paintBox, "swatch", Color.clear, UiKit.Circle);
                    ring.type = Image.Type.Simple;
                    At(ring, TopLeft, i % 5 * 52f, y - 80f - i / 5 * 50f, i % 5 * 52f + 48f, y - 32f - i / 5 * 50f);
                    var dot = UiKit.Btn(ring.transform, "color", "", 12, c, c, () => PaintIt(c, what), UiKit.Circle);
                    ((RectTransform)dot.transform).Fill(5f);
                    swatches.Add((c, ring, what));
                }
            }

            var card = UiKit.Box(root, "Good at", UiKit.Panel, UiKit.Round);
            At(card, new Vector2(1f, 0.5f), -286f, -190f, -16f, 150f);
            var plate = At(UiKit.Rect("name", card.transform), TopLeft, 14f, -56f, 256f, -14f);
            nameField = CellEditor.MakeInput(plate, 21);
            nameField.characterLimit = 14;
            nameField.onValueChanged.AddListener(v => { if (!IsOpen || Design == null) return; Design.name = v; bookButtons[slot].GetComponentInChildren<Text>().text = v; });
            for (int i = 0; i < 4; i++)
            {
                float y = -68f - i * 34f;
                At(UiKit.Label(card.transform, HouseNumbers.BarNames[i], 17, UiKit.Ink), TopLeft, 18f, y - 28f, 104f, y);
                var well = UiKit.Box(card.transform, "bar", UiKit.Well, UiKit.Round);
                At(well, TopLeft, 106f, y - 22f, 254f, y - 6f);
                var change = UiKit.Box(well.transform, "change", Color.white, UiKit.Round);
                var fill = UiKit.Box(well.transform, "fill", i == 3 ? UiKit.Accent : UiKit.FillColor, UiKit.Round);
                foreach (var g in new[] { well, change, fill }) { g.raycastTarget = false; g.pixelsPerUnitMultiplier = 3f; }
                (bars[i], changes[i], changeImages[i]) = (fill.rectTransform, change.rectTransform, change);
            }
            numbers = UiKit.Label(card.transform, "", 16, UiKit.Muted, TextAnchor.UpperLeft);
            numbers.horizontalOverflow = HorizontalWrapMode.Wrap;
            At(numbers, TopLeft, 18f, -334f, 258f, -212f);

            var line = UiKit.Box(root, "Tip", UiKit.Panel, UiKit.Round);
            At(line, BottomMid, -480f, 14f, 480f, 60f);
            line.raycastTarget = false;
            tip = UiKit.Label(line.transform, Help, 18, UiKit.Ink, TextAnchor.MiddleCenter);
            // What is in the hand, until it is over the building.
            inHand = UiKit.Rect("in hand", root).gameObject.AddComponent<RawImage>();
            inHand.raycastTarget = false;
            inHand.rectTransform.sizeDelta = new Vector2(96f, 80f);
            inHand.uvRect = new Rect(0f, 0.09f, 1f, 0.82f);
            inHand.gameObject.SetActive(false);
            foreach (var b in root.GetComponentsInChildren<Button>(true)) b.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        /// A picture of a part, taken the first time it is needed.
        Texture Picture(HousePartDef d) => pictures.TryGetValue(d.id, out var made) && made != null ? made : pictures[d.id] = Photo(d, 176);

        RenderTexture Photo(HousePartDef def, int size)
        {
            var d = HouseDesign.Empty(CityKind.Home, game.Colour);
            int which = 0;
            if (def.slot != HouseSlot.Room) { d.parts.Add(new HousePart { id = "h-square" }); which = 1; }
            d.parts.Add(new HousePart { id = def.id, on = which - 1, up = 0f });
            var go = new GameObject("part picture");
            go.transform.position = StagePos + new Vector3(0f, 400f, 0f);
            var w = new Works();
            CityBuildings.Draw(w, d, which, CityBuildings.ColoursOf(d), 0.15f);
            var mesh = w.Build("part picture");
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Sea.Look("Works");
            var box = r.bounds;
            var cam = new GameObject("part camera").AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(0.1f, box.extents.magnitude * (def.slot == HouseSlot.Room || def.slot == HouseSlot.Roof ? 0.8f : 0.92f));
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 30f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.8f, 0.7f, 0.56f);
            cam.transform.rotation = Quaternion.Euler(18f, 212f, 0f);
            cam.transform.position = box.center - cam.transform.forward * 12f;
            var tex = new RenderTexture(size, size, 24) { name = "building part " + def.id, antiAliasing = 4, hideFlags = HideFlags.DontSave };
            cam.targetTexture = tex;
            cam.Render();
            cam.targetTexture = null;
            CellAssets.Kill(cam.gameObject);
            go.SetActive(false);
            CellAssets.Kill(go);
            CellAssets.Kill(mesh);
            return tex;
        }

        // ---------- Opening and leaving ----------

        public void Open(CityKind which, Action whenDone)
        {
            (done, kind) = (whenDone, which);
            book = game.data.modern.House(which);
            stage.gameObject.SetActive(true);
            canvas.enabled = true;
            (yaw, pitch, zoom) = (205f, 16f, 1f);
            held = pointed = null;
            (hover, grabbed, folder) = (-1, -1, 0);
            title.text = CityBuildings.Of(which).name;
            IsOpen = true;
            Choose(book.chosen);
            Step(0f);
        }

        /// The page that is open now is what is built from now on, if it can be built.
        public void Finish()
        {
            if (!IsOpen) return;
            LetGo();
            foreach (var d in book.pages) if (string.IsNullOrWhiteSpace(d.name)) d.name = HouseDesign.Name(new System.Random(book.pages.IndexOf(d) + 7));
            if (Design == null || Design.Missing() == null) book.chosen = slot;
            else if (book.chosen == slot) book.chosen = 0;
            IsOpen = false;
            Clear();
            stage.gameObject.SetActive(false);
            canvas.enabled = false;
            done?.Invoke();
        }

        /// Another page of the book. (Behind the last one is an empty one.)
        public void Choose(int i)
        {
            LetGo();
            if (i > book.pages.Count)
            {
                i = book.pages.Count + 1;
                var d = HouseDesign.Starter(kind, game.Colour);
                d.name = HouseDesign.Name(new System.Random(i * 31 + game.data.map + (int)kind * 7));
                book.pages.Add(d);
            }
            slot = i;
            undo.Clear();
            Rebuild();
        }

        public void OpenFolder(int n) { folder = n; pointed = null; Refresh(); }

        // ---------- Changing it ----------

        void Remember() => Remember(Design);
        void Remember(HouseDesign d) { undo.Add(JsonUtility.ToJson(d)); if (undo.Count > 60) undo.RemoveAt(0); }

        public void Undo()
        {
            if (undo.Count == 0 || Design == null) return;
            LetGo();
            book.pages[slot - 1] = JsonUtility.FromJson<HouseDesign>(undo[undo.Count - 1]);
            undo.RemoveAt(undo.Count - 1);
            Rebuild();
        }

        /// Puts one where it goes best, as a click on the shelf does. Gives back whether it was put on.
        public bool Put(HousePartDef d)
        {
            if (Design == null || !game.Has(d)) return false;
            var next = Design.Clone();
            if (!Best(next, d)) { refused = next.Full(d) ?? (d.slot == HouseSlot.Room ? "There is no room for it. Take something away first." : "It needs a room first."); return false; }
            Change(next);
            return true;
        }

        void Change(HouseDesign next)
        {
            Remember();
            book.pages[slot - 1] = next;
            game.sounds.War("Part", game.cam.transform.position, 0.6f, 0.05f);
            Rebuild();
        }

        /// Where a part goes that nobody has shown a place.
        static bool Best(HouseDesign d, HousePartDef def)
        {
            var p = new HousePart { id = def.id };
            var rooms = d.Rooms.ToList();
            float highest = HouseDesign.Highest(d.Kind), limit = HouseDesign.Limit(d.Kind);
            if (def.slot == HouseSlot.Room)
            {
                if (rooms.Count == 0) return d.Add(p) >= 0;
                if (d.Full(def) != null) return false;
                // On the ground where nothing is, or else on top.
                if (d.Kind != CityKind.Tower)
                    for (int i = 0; i < 12; i++)
                    {
                        float a = (90f + (i + 1) / 2 * (i % 2 == 0 ? 30f : -30f)) * Mathf.Deg2Rad;
                        (p.x, p.z) = (Mathf.Sin(a) * limit * 0.62f, Mathf.Cos(a) * limit * 0.62f);
                        if (rooms.All(r => d.parts[r].on >= 0 || new Vector2(d.parts[r].x - p.x, d.parts[r].z - p.z).magnitude > (HouseDesign.FormOf(d.parts[r]).x + HouseDesign.FormOf(p).x) * 0.72f)) return d.Add(p) >= 0;
                    }
                foreach (int r in rooms.Where(r => !d.Covered(r)).OrderBy(d.Top))
                {
                    p.size = Mathf.Max(HouseDesign.Small, d.parts[r].size * 0.85f);
                    if (d.Top(r) + HouseDesign.FormOf(p).Whole > highest) continue;
                    (p.on, p.x, p.z) = (r, d.parts[r].x, d.parts[r].z);
                    return d.Add(p) >= 0;
                }
                return false;
            }
            if (rooms.Count == 0) return false;
            int front = rooms.Where(r => d.parts[r].on < 0).OrderByDescending(r => d.parts[r].z + HouseDesign.FormOf(d.parts[r]).z).First(), peak = d.Peak;
            bool Free(int room, float angle, float near) => !d.parts.Exists(q => q.on == room && (q.Is(HouseSlot.Door) || q.Is(HouseSlot.Window) || q.id == "h-balcony") && Mathf.Abs(Mathf.DeltaAngle(q.angle, angle)) < near);
            bool Somewhere(IEnumerable<int> where, float up)
            {
                foreach (int r in where) foreach (float a in new[] { 0f, 40f, -40f, 90f, -90f, 180f, 140f, -140f })
                    if (Free(r, a, 32f)) { (p.on, p.angle, p.up) = (r, a, up); return d.Add(p) >= 0; }
                return false;
            }
            switch (def.slot)
            {
                case HouseSlot.Roof:
                    // (On every room that has none, or all of them get this one.)
                    var bare = rooms.Where(r => d.RoofOf(r) < 0).ToList();
                    foreach (int r in bare.Count > 0 ? bare : rooms) d.Add(new HousePart { id = def.id, on = r });
                    return true;
                case HouseSlot.Door:
                    int old = d.parts.FindIndex(q => q.Is(HouseSlot.Door));
                    if (old >= 0) { d.parts[old].id = def.id; return true; }
                    (p.on, p.up) = (front, 0f);
                    return d.Add(p) >= 0;
                case HouseSlot.Window: return Somewhere(rooms.OrderBy(d.Base), 0.32f);
                case HouseSlot.Lamp: (p.on, p.angle, p.up) = (front, 27f, def.id == "h-bowl" ? 0f : 0.6f); return d.Add(p) >= 0;
                case HouseSlot.Flag when def.id == "h-banner": (p.on, p.angle, p.up) = (front, -42f, 0.85f); return d.Add(p) >= 0;
                case HouseSlot.Flag: p.on = peak; return d.Add(p) >= 0;
                default:
                    if (def.id == "h-chimney") { (p.on, p.x, p.z) = (peak, 0.35f, -0.4f); return d.Add(p) >= 0; }
                    if (def.id == "h-balcony") return Somewhere(rooms.Where(r => d.parts[r].on >= 0).Concat(rooms), 0.05f);
                    if (def.id == "h-steps") { var door = d.parts.Find(q => q.Is(HouseSlot.Door)); (p.on, p.angle, p.up) = (door?.on ?? front, door?.angle ?? 0f, 0f); return d.Add(p) >= 0; }
                    (p.on, p.angle, p.up) = (front, def.id == "h-wheel" ? 90f : -90f, def.id == "h-wheel" ? 0.55f : 0f);
                    return d.Add(p) >= 0;
            }
        }

        public void TakeOff(int i)
        {
            var next = Design.Clone();
            next.Remove(i);
            Change(next);
        }

        public void PaintIt(Color c, int what)
        {
            if (Design == null) return;
            Remember();
            if (what == 0) Design.main = c; else if (what == 1) Design.second = c; else Design.walls = c;
            Rebuild();
        }

        /// One of any parts you have, in any colours.
        public void Surprise()
        {
            LetGo();
            if (slot == 0) { if (book.pages.Count < HouseDesign.Book - 1) Choose(99); else Choose(1); }
            Remember();
            var dice = new System.Random(UnityEngine.Random.Range(0, 1 << 30));
            Color Any() { var c = CreatureEditor.Swatches[dice.Next(14)]; c.a = 1f; return c; }
            string name = Design.name;
            var d = HouseDesign.Surprise(kind, dice, game.Has, dice.Next(2) == 0 ? game.Colour : Any());
            if (dice.Next(3) == 0) d.walls = Color.Lerp(Any(), new Color(0.97f, 0.92f, 0.8f), 0.6f);
            d.name = name;
            book.pages[slot - 1] = d;
            Rebuild();
        }

        void Rebuild()
        {
            hover = -1;
            refused = null;
            pop = 1f;
            Shape(Design);
            Refresh();
        }

        void Clear()
        {
            foreach (var (t, mesh) in shown) { t.gameObject.SetActive(false); CellAssets.Kill(t.gameObject); CellAssets.Kill(mesh); }
            shown.Clear();
            shapes.Clear();
        }

        /// Draws it, each part for itself.
        void Shape(HouseDesign d)
        {
            Clear();
            tried = null;
            model.localScale = Vector3.one * Size * (d != null ? Unit : 1f);
            void Show(string what, Mesh mesh)
            {
                var t = new GameObject(what).transform;
                t.SetParent(model, false);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
                shown.Add((t, mesh));
            }
            if (d == null) { var w = CityBuildings.Model(kind, 0, CityBuildings.Colours.Of(game.Colour)); Show("usual", w.Build("usual")); Cut(shown[0].mesh, 0.1f / Size); return; }
            var c = CityBuildings.ColoursOf(d);
            for (int i = 0; i < d.parts.Count; i++)
            {
                var w = new Works();
                CityBuildings.Draw(w, d, i, c, 0.12f / (Size * Unit));
                Show(d.parts[i].id, w.Build(d.parts[i].id));
            }
        }

        /// (The foundations of the usual ones go deep into the ground. Here they would come out under the table.)
        static void Cut(Mesh m, float foot)
        {
            var at = m.vertices;
            for (int i = 0; i < at.Length; i++) at[i].y = Mathf.Max(at[i].y, -foot);
            m.vertices = at;
            m.RecalculateBounds();
        }

        static float Bar(HouseNumbers n, int i, CityKind k) => i == 0 ? n.room / 2f : i == 1 ? n.strength / 2f : i == 2 ? n.beauty / 2f : n.price / (HouseDesign.Price(k) * 2.2f);

        void Refresh()
        {
            var d = Design;
            var n = d != null ? d.Numbers() : HouseNumbers.Usual;
            if (d == null) n.price = HouseDesign.Price(kind);
            for (int i = 0; i < bookButtons.Count; i++)
            {
                bookButtons[i].gameObject.SetActive(i <= book.pages.Count + 1);
                bookButtons[i].image.color = i == slot ? UiKit.Accent : UiKit.ButtonBg;
                var t = bookButtons[i].GetComponentInChildren<Text>();
                t.text = i == 0 ? "The usual" : i <= book.pages.Count ? book.pages[i - 1].name : "+ New";
                t.color = i == slot ? UiKit.AccentInk : UiKit.Ink;
            }
            string name = d != null ? d.name : "The usual";
            if (nameField.text != name) nameField.SetTextWithoutNotify(name);
            nameField.interactable = d != null;
            for (int i = 0; i <= Paint; i++)
            {
                folderButtons[i].image.color = i == folder ? UiKit.Accent : UiKit.ButtonBg;
                folderButtons[i].GetComponentInChildren<Text>().color = i == folder ? UiKit.AccentInk : UiKit.Ink;
            }
            tileBox.gameObject.SetActive(folder != Paint);
            paintBox.gameObject.SetActive(folder == Paint);
            foreach (var t in tiles)
            {
                t.go.SetActive(folder != Paint && t.def.slot == HouseParts.Slots[folder].slot);
                t.back.color = d != null && d.parts.Exists(p => p.id == t.def.id) ? UiKit.Accent : UiKit.Well;
                t.padlock.gameObject.SetActive(!game.Has(t.def));
            }
            foreach (var (c, ring, what) in swatches) ring.color = d != null && Same(c, what == 0 ? d.main : what == 1 ? d.second : d.walls) ? UiKit.Ink : Color.clear;
            undoButton.interactable = undo.Count > 0 && d != null;

            var about = pointed ?? Hover?.Def;
            partName.text = about == null ? "" : about.name;
            partText.text = about == null ? "" : game.Has(about) ? about.about : Locked;

            // With the part under the cursor: how the bars would change.
            var next = n;
            if (pointed != null && d != null && game.Has(pointed)) { var with = d.Clone(); if (Best(with, pointed)) next = with.Numbers(); }
            for (int i = 0; i < 4; i++)
            {
                float a = Bar(n, i, kind), b = Bar(next, i, kind);
                bool more = b > a + 0.004f, less = b < a - 0.004f;
                UiKit.SetMeter(bars[i], Mathf.Clamp01(Mathf.Min(a, b)), 2f);
                UiKit.SetMeter(changes[i], more || less ? Mathf.Clamp01(Mathf.Max(a, b)) : 0f, 2f);
                changeImages[i].color = more != (i == 3) ? new Color(0.85f, 1f, 0.7f) : new Color(0.95f, 0.35f, 0.25f);
            }
            numbers.text = $"{next.price} shells.\n{Good(kind)}";
        }

        /// What its bars are good for, in a few words.
        public static string Good(CityKind k) => k switch
        {
            CityKind.Home => "Room: more people to work near by. Strength: thieves get less. Beauty: content people.",
            CityKind.Workshop => "Room: more shells every day. Strength: thieves get less. Beauty: content people.",
            CityKind.Joy => "Beauty is what counts here: it makes people content.",
            CityKind.Tower => "Room: more hands, so it shoots faster. Strength: it stands longer. Beauty: content people.",
            _ => "Room: more shells every day. Strength: its gate holds longer. Beauty: content people.",
        };

        static bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f;

        // ---------- The mouse ----------

        void Pick(HousePartDef d)
        {
            if (held != null || grabbed >= 0) return;
            if (Design == null) { refused = UsualHelp; return; }
            if (!game.Has(d)) return;
            refused = Design.Full(d);
            if (refused != null && d.slot != HouseSlot.Roof) return;
            held = d;
            heldFor = 0f;
            before = Design;
        }

        void LetGo()
        {
            // (What was only tried is gone again.)
            if (before != null && Design != null && book.pages[slot - 1] != before) { book.pages[slot - 1] = before; Shape(before); }
            before = null;
            held = null;
            grabbed = -1;
            off = orbiting = moved = false;
            if (inHand != null) inHand.gameObject.SetActive(false);
        }

        float Hit(int i, Ray ray)
        {
            var (t, mesh) = shown[i];
            var o = t.InverseTransformPoint(ray.origin);
            var d = t.InverseTransformVector(ray.direction);
            if (!mesh.bounds.IntersectRay(new Ray(o, d))) return float.MaxValue;
            if (!shapes.TryGetValue(mesh, out var s)) shapes[mesh] = s = (mesh.vertices, mesh.triangles);
            float least = float.MaxValue;
            for (int k = 0; k < s.tris.Length; k += 3)
            {
                Vector3 a = s.at[s.tris[k]], e = s.at[s.tris[k + 1]] - a, f = s.at[s.tris[k + 2]] - a, h = Vector3.Cross(d, f);
                float det = Vector3.Dot(e, h);
                if (Mathf.Abs(det) < 1e-9f) continue;
                var q = o - a;
                float u = Vector3.Dot(q, h) / det;
                if (u < 0f || u > 1f) continue;
                var c = Vector3.Cross(q, e);
                float v = Vector3.Dot(d, c) / det;
                if (v < 0f || u + v > 1f) continue;
                float far = Vector3.Dot(f, c) / det;
                if (far > 0f && far < least) least = far;
            }
            return least;
        }

        /// The building as it was when the mouse took something: where the mouse is on it. (Not on what it holds itself, or that would run away from it.)
        bool OnRoom(HouseDesign d, Ray ray, Func<int, bool> not, out int room, out Vector3 at)
        {
            (room, at) = (-1, Vector3.zero);
            var o = model.InverseTransformPoint(ray.origin);
            var dir = model.InverseTransformVector(ray.direction);
            float least = float.MaxValue;
            foreach (int i in d.Rooms)
            {
                if (not(i)) continue;
                // (A plain box or pillar round the room is good enough, and doesn't change with what is on it.)
                var p = d.parts[i];
                var f = HouseDesign.FormOf(p);
                var turn = Quaternion.Euler(0f, -p.turn, 0f);
                Vector3 low = new Vector3(p.x, d.Base(i), p.z), a = turn * (o - low), b = turn * dir;
                float wide = f.round ? Mathf.Lerp(f.foot, f.top, 0.5f) : 0f, t = float.MaxValue;
                float cap = f.Whole + (d.Covered(i) ? 0f : Mathf.Min(0.7f, d.RoofHigh(i) * 0.5f));
                void Try(float s) { if (s <= 0f || s >= t) return; var q = a + b * s; if (q.y < -0.01f || q.y > cap + 0.01f) return; if (f.round ? new Vector2(q.x, q.z).magnitude > wide * 1.01f : Mathf.Abs(q.x) > f.x * 1.01f || Mathf.Abs(q.z) > f.z * 1.01f) return; t = s; }
                if (Mathf.Abs(b.y) > 1e-6f) Try((cap - a.y) / b.y);
                if (f.round)
                {
                    float qa = b.x * b.x + b.z * b.z, qb = a.x * b.x + a.z * b.z, qc = a.x * a.x + a.z * a.z - wide * wide, root = qb * qb - qa * qc;
                    if (qa > 1e-9f && root > 0f) Try((-qb - Mathf.Sqrt(root)) / qa);
                }
                else
                {
                    if (Mathf.Abs(b.x) > 1e-6f) foreach (float s in new[] { -1f, 1f }) Try((s * f.x - a.x) / b.x);
                    if (Mathf.Abs(b.z) > 1e-6f) foreach (float s in new[] { -1f, 1f }) Try((s * f.z - a.z) / b.z);
                }
                if (t < least) (least, room, at) = (t, i, o + dir * t);
            }
            return room >= 0;
        }

        /// Puts a part where the mouse is; false: it can't be there.
        bool Place(HouseDesign d, int i, Ray ray)
        {
            var p = d.parts[i];
            var slot_ = p.Def.slot;
            refused = null;
            bool on = OnRoom(d, ray, k => slot_ == HouseSlot.Room && d.Rests(k, i), out int room, out var at);
            if (slot_ == HouseSlot.Room)
            {
                float x, z;
                int under = -1;
                var own = HouseDesign.FormOf(p);
                if (on)
                {
                    var r = d.parts[room];
                    var f = HouseDesign.FormOf(r);
                    if (at.y > d.Base(room) + f.lift + f.high * 0.5f) (under, x, z) = (room, at.x, at.z);
                    else
                    {
                        // Against its wall: beside it.
                        var out_ = new Vector2(at.x - r.x, at.z - r.z).normalized * (Mathf.Min(f.x, f.z) + Mathf.Min(own.x, own.z)) * 0.95f;
                        (x, z) = (r.x + out_.x, r.z + out_.y);
                    }
                }
                else
                {
                    var o = model.InverseTransformPoint(ray.origin);
                    var dir = model.InverseTransformVector(ray.direction);
                    if (dir.y > -1e-4f) return false;
                    var g = o + dir * (-o.y / dir.y);
                    if (new Vector2(g.x, g.z).magnitude > HouseDesign.Limit(kind) * 1.25f) return false;
                    (x, z) = (g.x, g.z);
                }
                if (under >= 0)
                {
                    // (Nearly in the middle is in the middle.)
                    if (new Vector2(x - d.parts[under].x, z - d.parts[under].z).magnitude < 0.32f) (x, z) = (d.parts[under].x, d.parts[under].z);
                    float tall = d.Rooms.Where(k => d.Rests(k, i)).Max(k => d.Top(k)) - d.Base(i);
                    if (d.Top(under) + tall > HouseDesign.Highest(kind)) { refused = "That would be too high."; return false; }
                }
                else (x, z) = (Mathf.Round(x * 5f) / 5f, Mathf.Round(z * 5f) / 5f);
                p.on = under;
                d.Move(i, x, z);
                d.Fit();
                return true;
            }
            if (!on) return false;
            if (slot_ == HouseSlot.Roof) { p.on = room; Single(d, i); return true; }
            // (One gets in at the ground.)
            if (slot_ == HouseSlot.Door || p.id == "h-steps" || p.id == "h-bowl") room = d.Lowest(room);
            p.on = room;
            var place = d.parts[room];
            if (p.id == "h-chimney") { var q = Quaternion.Euler(0f, -place.turn, 0f) * new Vector3(at.x - place.x, 0f, at.z - place.z); (p.x, p.z) = (q.x, q.z); return true; }
            p.angle = Mathf.Atan2(at.x - place.x, at.z - place.z) * Mathf.Rad2Deg;
            // (Things nearly in the middle of the front are in its middle.)
            float straight = Mathf.Round(Mathf.DeltaAngle(place.turn, p.angle) / 90f) * 90f + place.turn;
            if (Mathf.Abs(Mathf.DeltaAngle(p.angle, straight)) < 7f) p.angle = straight;
            var form = HouseDesign.FormOf(place);
            float up = Mathf.InverseLerp(d.Base(room) + form.lift, d.Base(room) + form.Whole, at.y);
            p.up = slot_ == HouseSlot.Door || p.id == "h-steps" || p.id == "h-bowl" || p.id == "h-ivy" ? 0f : p.id == "h-balcony" ? Mathf.Clamp(up, 0.04f, 0.35f) : p.id == "h-banner" ? Mathf.Clamp(up, 0.6f, 0.92f) : Mathf.Clamp(up, 0.2f, 0.72f);
            return true;
        }

        /// One moment of the mouse: where it is, whether it is on a panel, its button and its wheel.
        public void Mouse(Vector2 at, bool overUi, bool pressed, bool down, float wheel, Vector2 by, float dt)
        {
            var ray = game.cam.ScreenPointToRay(at);
            if (held != null)
            {
                heldFor += dt;
                HouseDesign next = null;
                if (!overUi)
                {
                    next = before.Clone();
                    next.parts.Add(new HousePart { id = held.id });
                    if (!Place(next, next.parts.Count - 1, ray)) next = null;
                }
                if (!down)
                {
                    // (A click puts it on as well.)
                    var d = held;
                    bool click = overUi && heldFor < 0.35f;
                    string why = refused;
                    LetGo();
                    if (next != null) Change(next); else if (click) Put(d); else refused = why;
                    return;
                }
                Try(next ?? before);
                Hand(held, at, next == null);
                return;
            }
            if (grabbed >= 0)
            {
                if ((at - pressedAt).magnitude > 6f) moved = true;
                HouseDesign next = null;
                if (moved && !overUi)
                {
                    next = before.Clone();
                    if (!Place(next, grabbed, ray)) next = null;
                }
                off = moved && next == null && refused == null;
                if (!down)
                {
                    int g = grabbed;
                    bool gone = off, stays = !moved || next == null;
                    LetGo();
                    if (gone) TakeOff(g);
                    else if (!stays) Change(next);
                    else if (!moved && Design.parts[g].Is(HouseSlot.Room) && (at - pressedAt).magnitude <= 6f) TurnRoom(g);
                    else Rebuild();
                    return;
                }
                if (!moved) return;
                if (off) { var without = before.Clone(); without.Remove(grabbed); Try(without); } else Try(next ?? before);
                Hand(before.parts[grabbed].Def, at, off);
                return;
            }
            int under = -1;
            if (Design != null && !overUi && !orbiting)
            {
                float least = float.MaxValue;
                for (int i = 0; i < shown.Count; i++) { float far = Hit(i, ray); if (far < least) (least, under) = (far, i); }
            }
            if (under != hover) { hover = under; Refresh(); }
            if (pressed && !overUi)
            {
                refused = null;
                if (hover >= 0)
                {
                    (grabbed, pressedAt, before, moved) = (hover, at, Design, false);
                    folder = Array.FindIndex(HouseParts.Slots, s => s.slot == Hover.Def.slot);
                    Refresh();
                    return;
                }
                if (Design == null) refused = UsualHelp;
                orbiting = true;
            }
            if (!down) orbiting = false;
            if (orbiting) { yaw += by.x * 0.3f; pitch = Mathf.Clamp(pitch - by.y * 0.2f, 4f, 70f); }
            if (Mathf.Abs(wheel) < 0.01f || overUi) return;
            if (hover < 0) { zoom = Mathf.Clamp(zoom * (wheel > 0f ? 0.93f : 1.075f), 0.55f, 1.6f); return; }
            // (One run of scrolling is one step to undo.)
            if (clock - scrolledAt > 0.8f) Remember();
            scrolledAt = clock;
            var sized = Hover;
            float was = sized.size;
            sized.size = Mathf.Clamp(sized.size * (wheel > 0f ? 1.05f : 0.952f), HouseDesign.Small, HouseDesign.Big);
            Design.Fit();
            if (Design.Rooms.Max(i => Design.Top(i)) > HouseDesign.Highest(kind) + 0.001f) { sized.size = was; Design.Fit(); }
            int keep = hover;
            Shape(Design);
            hover = keep;
            Refresh();
        }

        /// (Only one roof for each room.)
        static void Single(HouseDesign d, int roof)
        {
            int room = d.parts[roof].on;
            for (int i = d.parts.Count - 1; i >= 0; i--) if (i != roof && d.parts[i].on == room && d.parts[i].Is(HouseSlot.Roof)) { d.Remove(i); if (i < roof) roof--; }
        }

        void TurnRoom(int i)
        {
            var next = Design.Clone();
            var p = next.parts[i];
            float by = p.id == "h-long" ? 90f : 45f;
            // (What is on it turns along.)
            foreach (var q in next.parts) if (q.on == i && !q.Is(HouseSlot.Room)) q.angle += by;
            p.turn = Mathf.Repeat(p.turn + by, 360f);
            next.Fit();
            Change(next);
        }

        string tried;
        /// Shows it as it would be, without changing the book for good.
        void Try(HouseDesign d)
        {
            string now = JsonUtility.ToJson(d);
            if (now == tried && book.pages[slot - 1] == d) return;
            if (now != tried) { Shape(d); tried = now; }
            book.pages[slot - 1] = d;
        }

        void Hand(HousePartDef d, Vector2 at, bool show)
        {
            if (inHand.gameObject.activeSelf != show) inHand.gameObject.SetActive(show);
            if (!show) return;
            inHand.texture = Picture(d);
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)canvas.transform, at, canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var p);
            inHand.rectTransform.localPosition = p + new Vector2(34f, -30f);
        }

        // ---------- Every moment ----------

        public void Step(float dt)
        {
            clock += dt;
            pop = Mathf.MoveTowards(pop, 0f, dt * 3.2f);
            float squash = Mathf.Sin(pop * Mathf.PI * 2f) * 0.03f * pop, size = Size * (Design != null ? Unit : 1f);
            model.localScale = new Vector3(1f + squash, 1f - squash, 1f + squash) * size;
            // The part under the mouse stands out a little.
            for (int i = 0; i < shown.Count; i++)
            {
                float glow = i == hover && grabbed < 0 && Design != null ? 0.02f * (1f + 0.4f * Mathf.Sin(clock * 6f)) : 0f;
                var mid = shown[i].mesh.bounds.center;
                shown[i].t.localScale = Vector3.one * (1f + glow);
                shown[i].t.localPosition = -mid * glow;
            }
            float half = Mathf.Tan(20f * Mathf.Deg2Rad), shape = Mathf.Max(0.5f, game.cam.aspect), wide = Mathf.Max(900f, ((RectTransform)canvas.transform).rect.width);
            float left = 448f / wide, right = 1f - 298f / wide;
            // (As high as it could be built, so that it doesn't jump while something is dragged.)
            float tall = (Design != null ? HouseDesign.Highest(kind) * 0.86f * Unit : CityBuildings.Of(kind).high * 0.9f) * Size;
            float far = Mathf.Max(4.1f / (2f * half * shape * (right - left)), (tall + 0.5f) * 1.42f / (2f * half)) * zoom + 0.8f;
            var turn = Quaternion.Euler(pitch, yaw, 0f);
            var middle = StagePos + Vector3.up * (Table + tall * 0.43f) - turn * Vector3.right * (left + right - 1f) * half * shape * far;
            var eye = middle - turn * Vector3.forward * far;
            eye.y = Mathf.Max(eye.y, StagePos.y + 0.4f);
            game.cam.transform.SetPositionAndRotation(eye, turn);
            game.cam.fieldOfView = 40f;

            var on = Hover;
            string need = Design?.Missing();
            tip.text = off ? OffHelp : refused ?? (grabbed >= 0 || held != null ? Help : on != null ? on.Is(HouseSlot.Room) ? RoomHelp : OnHelp : pointed != null && !game.Has(pointed) ? Locked : Design == null ? UsualHelp : need != null ? $"It still needs {need}." : folder == Paint ? PaintHelp : Help);
            tip.color = refused != null || on == null && need != null ? UiKit.Accent : UiKit.Ink;
        }

        void Update()
        {
            if (!IsOpen) return;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            var kb = Keyboard.current;
            if (kb != null && !nameField.isFocused && (kb.ctrlKey.isPressed || kb.leftCommandKey.isPressed) && kb.zKey.wasPressedThisFrame && held == null && grabbed < 0) Undo();
            if (mouse == null) return;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            Mouse(mouse.position.ReadValue(), overUi, mouse.leftButton.wasPressedThisFrame, mouse.leftButton.isPressed, mouse.scroll.ReadValue().y, mouse.delta.ReadValue(), Time.unscaledDeltaTime);
        }

        void OnDestroy() { Clear(); if (tableMesh != null) CellAssets.Kill(tableMesh); }
    }
}

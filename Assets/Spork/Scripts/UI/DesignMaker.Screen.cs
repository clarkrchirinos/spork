using System;
using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Spork.UI
{
    /// What is on the screen of the vehicle maker: a slim shelf at the left, the name and its pages above it, a few round buttons at the right, and Done.
    /// The middle belongs to the vehicle.
    public partial class DesignMaker
    {
        class Tile { public int kind; public DesignPartDef def; public GameObject go; public Image back, padlock; }

        /// How far the shelf reaches from the left.
        const float ShelfEnds = 372f;
        public Button doneButton, undoButton, redoButton, randomButton, mirrorButton, buildButton, pagesButton;
        public InputField nameField;
        /// The pages of the book; and the kinds of parts (the last one is the paint, above).
        public readonly List<Button> bookButtons = new List<Button>(), folderButtons = new List<Button>();
        readonly List<RawImage> folderPictures = new List<RawImage>();
        readonly List<Text> folderNames = new List<Text>();
        readonly List<Tile> tiles = new List<Tile>();
        readonly List<(Color color, Image ring, bool planks)> swatches = new List<(Color, Image, bool)>();
        readonly RectTransform[] bars = new RectTransform[6], changes = new RectTransform[6];
        readonly Image[] changeImages = new Image[6];
        readonly Text[] barNames = new Text[6];
        CanvasGroup good, line;
        Text numbers, tip, partName, partText, price, fullText;
        RectTransform goodBack;
        RectTransform tileBox, paintBox, pages, shelf, about, fullBar;
        DesignPartDef pointed;
        bool pointsGood;
        /// Which kind of parts was open before the paint.
        int shelf_;
        /// What was just said, until when, and whether it is because something can't be done.
        string said;
        float saidAt;
        bool no;
        static readonly Dictionary<string, Texture> pictures = new Dictionary<string, Texture>();
        static readonly Color Dark = new Color(0.17f, 0.085f, 0.04f);

        static RectTransform At(Component c, Vector2 anchor, float x0, float y0, float x1, float y1) => ((RectTransform)c.transform).Place(anchor, anchor, new Vector2(x0, y0), new Vector2(x1, y1));
        static readonly Vector2 TopLeft = Vector2.up, TopRight = Vector2.one, TopMid = new Vector2(0.5f, 1f), BottomMid = new Vector2(0.5f, 0f), BottomRight = new Vector2(1f, 0f);

        void Say(string what, bool not = false) => (said, saidAt, no) = (what, clock, not);

        static void Listen(Component c, EventTriggerType kind, Action a)
        {
            var trigger = c.gameObject.GetComponent<EventTrigger>();
            if (trigger == null) trigger = c.gameObject.AddComponent<EventTrigger>();
            var e = new EventTrigger.Entry { eventID = kind };
            e.callback.AddListener(_ => a());
            trigger.triggers.Add(e);
        }

        /// A name that is only seen while the mouse is on it.
        static Text Named(Component on, string name, bool leftOf)
        {
            var box = UiKit.Box(on.transform, "its name", new Color(0.13f, 0.07f, 0.05f, 0.94f), UiKit.Round);
            box.raycastTarget = false;
            var t = UiKit.Label(box.transform, name, 17, UiKit.Ink, TextAnchor.MiddleCenter);
            float w = 26f + name.Length * 9.5f;
            At(box, new Vector2(leftOf ? 0f : 1f, 0.5f), leftOf ? -w - 8f : 8f, -17f, leftOf ? -8f : w + 8f, 17f);
            void See(bool yes) => (box.enabled, t.enabled) = (yes, yes);
            See(false);
            Listen(on, EventTriggerType.PointerEnter, () => See(true));
            Listen(on, EventTriggerType.PointerExit, () => See(false));
            return t;
        }

        Button RoundButton(Transform root, string name, Icon icon, float top, UnityEngine.Events.UnityAction act)
        {
            var b = UiKit.Btn(root, name, "", 16, UiKit.ButtonBg, UiKit.Ink, act, UiKit.Circle);
            b.image.type = Image.Type.Simple;
            At(b, TopRight, -72f, top - 54f, -18f, top);
            var pic = UiKit.Rect("icon", b.transform).Fill(11f).gameObject.AddComponent<Image>();
            pic.sprite = Drawn(icon);
            pic.color = UiKit.Ink;
            pic.raycastTarget = false;
            Named(b, name, true);
            return b;
        }

        void BuildScreen(Transform root)
        {
            // (Below everything else.)
            handles = UiKit.Rect("handles", root).Fill().gameObject.AddComponent<DesignHandles>();
            handles.raycastTarget = false;

            // Build or paint.
            var both = UiKit.Box(root, "Build or paint", UiKit.Panel, UiKit.Round);
            At(both, TopMid, -122f, -66f, 122f, -14f);
            buildButton = UiKit.Btn(both.transform, "Build", "Build", 20, UiKit.ButtonBg, UiKit.Ink, () => OpenFolder(shelf_));
            At(buildButton, TopLeft, 6f, -46f, 119f, -6f);
            var paint = UiKit.Btn(both.transform, "Paint it", "Paint", 20, UiKit.ButtonBg, UiKit.Ink, () => OpenFolder(Paint));
            At(paint, TopLeft, 125f, -46f, 238f, -6f);

            undoButton = RoundButton(root, "Undo", Icon.Undo, -16f, Undo);
            redoButton = RoundButton(root, "Redo", Icon.Redo, -80f, Redo);
            randomButton = RoundButton(root, "Surprise", Icon.Dice, -144f, Surprise);

            doneButton = UiKit.Btn(root, "Done", "Done", 28, UiKit.Accent, UiKit.AccentInk, Finish);
            At(doneButton, BottomRight, -158f, 18f, -18f, 82f);
            mirrorButton = UiKit.Btn(root, "Mirror", "", 17, UiKit.ButtonBg, UiKit.Ink, () => SetMirror(!mirror));
            At(mirrorButton, BottomRight, -272f, 18f, -168f, 82f);

            // What it is good at: thin lines on a dark strip, so that they can be read before the stones, too.
            var card = UiKit.Rect("Good at", root);
            At(card, BottomRight, -272f, 92f, -18f, 330f);
            good = card.gameObject.AddComponent<CanvasGroup>();
            var feel = card.gameObject.AddComponent<Image>();
            feel.color = Color.clear;
            Listen(card, EventTriggerType.PointerEnter, () => { pointsGood = true; Refresh(); });
            Listen(card, EventTriggerType.PointerExit, () => { pointsGood = false; Refresh(); });
            var strip = UiKit.Box(card, "strip", new Color(0.13f, 0.07f, 0.05f, 0.8f), UiKit.Round);
            strip.raycastTarget = false;
            goodBack = strip.rectTransform;
            for (int i = 0; i < 6; i++)
            {
                At(barNames[i] = UiKit.Label(card, "", 16, UiKit.Ink, TextAnchor.MiddleLeft), Vector2.zero, 12f, 0f, 110f, 24f);
                var well = UiKit.Box(card, "bar", new Color(1f, 0.93f, 0.78f, 0.2f), UiKit.Round);
                At(well, Vector2.zero, 110f, 0f, 254f, 7f);
                var change = UiKit.Box(well.transform, "change", Color.white, UiKit.Round);
                var fill = UiKit.Box(well.transform, "fill", i == 5 ? UiKit.Accent : new Color(1f, 0.93f, 0.78f), UiKit.Round);
                foreach (var g in new[] { well, change, fill }) { g.raycastTarget = false; g.pixelsPerUnitMultiplier = 6f; }
                (bars[i], changes[i], changeImages[i]) = (fill.rectTransform, change.rectTransform, change);
            }
            numbers = UiKit.Label(card, "", 15, UiKit.Ink, TextAnchor.LowerLeft);

            // The shelf.
            var shelfBox = UiKit.Box(root, "Shelf", UiKit.Panel, UiKit.Round);
            shelf = At(shelfBox, TopLeft, 16f, -706f, ShelfEnds - 6f, -80f);
            tileBox = At(UiKit.Rect("tiles", shelf), TopLeft, 72f, -600f, 344f, -12f);
            foreach (var (what, def) in Enumerable.Range(0, DesignParts.Kinds).SelectMany(k => DesignParts.Blocks.Concat(DesignParts.AllOf(k)).Select(d => (k, d))))
            {
                var d = def;
                var row = (d.slot == PartSlot.Body ? DesignParts.Blocks.Concat(DesignParts.BodiesOf(what)) : DesignParts.AllOf(what).Where(x => x.slot == d.slot)).ToList();
                int i = row.IndexOf(d);
                // Two big ones side by side; three smaller ones, if there are many.
                int across = row.Count > 10 ? 3 : 2;
                float w = 272f / across, h = across == 3 ? 92f : 116f;
                var back = UiKit.Box(tileBox, d.id, Color.clear, UiKit.Round);
                At(back, TopLeft, i % across * w + 2f, -(i / across + 1) * h + 2f, (i % across + 1) * w - 2f, -(i / across) * h - 2f);
                var pic = UiKit.Rect("picture", back.transform).Fill(3f).gameObject.AddComponent<RawImage>();
                pic.texture = Picture(what, d);
                float cut = Mathf.Clamp01(1f - (h - 10f) / (w - 10f));
                pic.uvRect = new Rect(0f, cut * 0.5f, 1f, 1f - cut);
                pic.raycastTarget = false;
                var lockImage = UiKit.Box(back.transform, "Padlock", Color.white, UiKit.Padlock);
                lockImage.type = Image.Type.Simple;
                lockImage.raycastTarget = false;
                At(lockImage, BottomRight, -32f, 4f, -6f, 30f);
                Listen(back, EventTriggerType.PointerDown, () => Pick(d));
                Listen(back, EventTriggerType.PointerEnter, () => { pointed = d; Beside((RectTransform)back.transform); Refresh(); });
                Listen(back, EventTriggerType.PointerExit, () => { if (pointed == d) { pointed = null; Refresh(); } });
                tiles.Add(new Tile { kind = what, def = d, go = back.gameObject, back = back, padlock = lockImage });
            }

            paintBox = At(UiKit.Rect("paint", shelf), TopLeft, 24f, -620f, 336f, -16f);
            BuildBrush(root);
            for (int row = 0; row < 2; row++)
            {
                bool planks = row == 1;
                float y = -row * 262f;
                At(UiKit.Label(wholeBox, planks ? "Planks" : "Paint", 20, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold), TopLeft, 4f, y - 30f, 260f, y);
                var colors = new[] { planks ? Design.Wood : game.Colour }.Concat(CreatureEditor.Swatches.Take(14)).ToArray();
                for (int i = 0; i < colors.Length; i++)
                {
                    var c = colors[i];
                    c.a = 1f;
                    var ring = UiKit.Box(wholeBox, "swatch", Color.clear, UiKit.Circle);
                    ring.type = Image.Type.Simple;
                    At(ring, TopLeft, i % 5 * 62f, y - 98f - i / 5 * 64f, i % 5 * 62f + 58f, y - 40f - i / 5 * 64f);
                    var dot = UiKit.Btn(ring.transform, "color", "", 12, c, c, () => PaintIt(c, planks), UiKit.Circle);
                    ((RectTransform)dot.transform).Fill(5f);
                    swatches.Add((c, ring, planks));
                }
            }

            // How full it is.
            var fullWell = UiKit.Box(shelf, "how full", UiKit.Well, UiKit.Round);
            At(fullWell, Vector2.zero, 74f, 12f, 342f, 18f);
            var much = UiKit.Box(fullWell.transform, "fill", UiKit.Accent, UiKit.Round);
            foreach (var g in new[] { fullWell, much }) { g.raycastTarget = false; g.pixelsPerUnitMultiplier = 6f; }
            fullBar = much.rectTransform;
            fullText = UiKit.Label(shelf, "", 14, UiKit.Muted, TextAnchor.LowerRight);
            At(fullText, Vector2.zero, 74f, 20f, 342f, 38f);

            // The kinds of parts, as pictures. (After the tiles, so that their names are over them.)
            for (int i = 0; i < Paint; i++)
            {
                int n = i;
                var b = UiKit.Btn(shelf, "folder " + i, "", 17, Color.clear, UiKit.Ink, () => OpenFolder(n), UiKit.Round);
                CellAssets.Kill(b.GetComponentInChildren<Text>().gameObject);
                At(b, TopLeft, 8f, -12f - (i + 1) * 64f + 6f, 66f, -12f - i * 64f);
                var pic = UiKit.Rect("picture", b.transform).Fill(3f).gameObject.AddComponent<RawImage>();
                pic.raycastTarget = false;
                folderPictures.Add(pic);
                folderNames.Add(Named(b, "Extras and all", false));
                folderButtons.Add(b);
            }
            folderButtons.Add(paint);

            // What a part is, beside it.
            var words = UiKit.Box(root, "about", new Color(0.13f, 0.07f, 0.05f, 0.94f), UiKit.Round);
            words.raycastTarget = false;
            about = words.rectTransform;
            partName = UiKit.Label(about, "", 19, UiKit.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
            partText = UiKit.Label(about, "", 16, UiKit.Ink, TextAnchor.UpperLeft);
            At(partName, TopLeft, 14f, -36f, 262f, -10f);
            At(partText, TopLeft, 14f, -112f, 262f, -38f);

            // What it is called and what it costs; and below it, the other pages of the book.
            var plate = At(UiKit.Rect("name", root), TopLeft, 16f, -66f, 210f, -16f);
            nameField = CellEditor.MakeInput(plate, 22);
            nameField.characterLimit = 14;
            nameField.onValueChanged.AddListener(v => { if (!IsOpen) return; Design.name = v; bookButtons[slot].GetComponentInChildren<Text>().text = v; });
            pagesButton = UiKit.Btn(root, "Pages", "", 16, UiKit.ButtonBg, UiKit.Ink, () => pages.gameObject.SetActive(!pages.gameObject.activeSelf));
            At(pagesButton, TopLeft, 216f, -62f, 258f, -20f);
            var arrow = UiKit.Rect("icon", pagesButton.transform).Fill(10f).gameObject.AddComponent<Image>();
            (arrow.sprite, arrow.color, arrow.raycastTarget) = (Drawn(Icon.Down), UiKit.Ink, false);
            price = UiKit.Label(root, "", 19, Dark, TextAnchor.MiddleLeft, FontStyle.Bold);
            At(price, TopLeft, 270f, -62f, 420f, -20f);
            var list = UiKit.Box(root, "Book", UiKit.Panel, UiKit.Round);
            pages = At(list, TopLeft, 16f, -82f - Design.Book * 48f, 258f, -72f);
            for (int i = 0; i < Design.Book; i++)
            {
                int n = i;
                var b = UiKit.Btn(pages, "design " + i, "", 18, UiKit.ButtonBg, UiKit.Ink, () => Choose(n));
                At(b, TopLeft, 7f, -7f - (i + 1) * 47f + 5f, 235f, -7f - i * 47f);
                bookButtons.Add(b);
            }
            pages.gameObject.SetActive(false);

            var help = UiKit.Box(root, "Tip", new Color(0.13f, 0.07f, 0.05f, 0.8f), UiKit.Round);
            At(help, BottomMid, -410f, 18f, 410f, 60f);
            help.raycastTarget = false;
            line = help.gameObject.AddComponent<CanvasGroup>();
            tip = UiKit.Label(help.transform, Help, 17, UiKit.Ink, TextAnchor.MiddleCenter);
            foreach (var b in root.GetComponentsInChildren<Button>(true)) b.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        /// The words about a part are right of the shelf, as high as its picture.
        void Beside(RectTransform tile)
        {
            float y = Mathf.Clamp(-80f - 12f + (tile.offsetMin.y + tile.offsetMax.y) * 0.5f + 58f, -600f, -80f);
            At(about, TopLeft, ShelfEnds + 4f, y - 118f, ShelfEnds + 280f, y);
        }

        /// Are the folders all there, one below the other on the shelf, each with its picture? (For the checks.)
        public bool FoldersStand
        {
            get
            {
                var wood = new Vector3[4];
                var c = new Vector3[4];
                shelf.GetWorldCorners(wood);
                float last = float.MaxValue;
                for (int i = 0; i < Slots.Length; i++)
                {
                    var r = (RectTransform)folderButtons[i].transform;
                    r.GetWorldCorners(c);
                    if (!folderButtons[i].gameObject.activeInHierarchy || folderPictures[i].texture == null || r.rect.width < 50f || r.rect.height < 50f) return false;
                    if (c[0].x < wood[0].x || c[2].x > wood[2].x || c[0].y < wood[0].y || c[2].y > Mathf.Min(last, wood[2].y)) return false;
                    last = c[0].y;
                }
                return true;
            }
        }

        /// What is there for the kind of vehicle that is made now.
        void Furnish()
        {
            for (int i = 0; i < Paint; i++)
            {
                folderButtons[i].gameObject.SetActive(i < Slots.Length);
                if (i >= Slots.Length) continue;
                var (slot, name) = Slots[i];
                // (Not looked for: a text that was thrown away a moment ago is still there until the next picture.)
                var label = folderNames[i];
                label.text = slot == PartSlot.Body ? "Blocks" : name;
                At(label.transform.parent, new Vector2(1f, 0.5f), 8f, -17f, 34f + label.text.Length * 9.5f, 17f);
                folderPictures[i].texture = Single(kind, slot == PartSlot.Body ? DesignParts.Of("block-box") : DesignParts.AllOf(kind).First(d => d.slot == slot));
            }
            // (There is only one great ship, and it costs nothing.)
            pagesButton.gameObject.SetActive(kind != 3);
            price.gameObject.SetActive(kind != 3);
            int lines = kind == 3 ? 5 : 6;
            for (int i = 0; i < 6; i++)
            {
                float y = 4f + (lines - 1 - i) * 25f;
                barNames[i].text = DesignNumbers.BarNames(kind)[i];
                barNames[i].gameObject.SetActive(i < lines);
                bars[i].parent.gameObject.SetActive(i < lines);
                At(barNames[i], Vector2.zero, 12f, y, 110f, y + 24f);
                At(bars[i].parent, Vector2.zero, 110f, y + 9f, 242f, y + 16f);
            }
            At(numbers, Vector2.zero, 12f, lines * 25f + 10f, 250f, 238f);
        }

        // ---------- Pictures ----------

        enum Icon { Undo, Redo, Dice, Down, BrushEdge, BrushStick, BrushTip }
        static readonly Dictionary<Icon, Sprite> icons = new Dictionary<Icon, Sprite>();
        /// A little picture in one colour, drawn dot by dot.
        static Sprite Drawn(Icon icon)
        {
            if (icons.TryGetValue(icon, out var made) && made != null) return made;
            const int size = 96;
            static float Line(Vector2 p, Vector2 a, Vector2 b, float wide) { var d = b - a; return (a + d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude) - p).magnitude - wide; }
            // A drop: round behind, thin in front.
            static float Bristles(Vector2 p) { var way = new Vector2(1f, 1f).normalized; float on = Mathf.Clamp(Vector2.Dot(p - new Vector2(6f, 6f), way), 0f, 44f); return (p - new Vector2(6f, 6f) - way * on).magnitude - 1f - 13f * Mathf.Sin(on / 44f * 1.9f); }
            // (How far a dot is from the drawing, in hundredths of its size.)
            float Gap(Vector2 p)
            {
                switch (icon)
                {
                    case Icon.Undo:
                    case Icon.Redo:
                    {
                        if (icon == Icon.Redo) p.x = 100f - p.x;
                        // Three quarters of a ring, open at the left, with a point at its upper end.
                        var q = p - new Vector2(54f, 46f);
                        float a = Mathf.Atan2(q.y, q.x) * Mathf.Rad2Deg, ring = a > 128f || a < -150f ? 99f : Mathf.Abs(q.magnitude - 29f) - 5.5f;
                        foreach (float end in new[] { 128f, -150f }) ring = Mathf.Min(ring, (q - new Vector2(Mathf.Cos(end * Mathf.Deg2Rad), Mathf.Sin(end * Mathf.Deg2Rad)) * 29f).magnitude - 5.5f);
                        var tipAt = new Vector2(20f, 62f);
                        return Mathf.Min(ring, Mathf.Min(Line(p, tipAt, new Vector2(20f, 86f), 5.5f), Line(p, tipAt, new Vector2(44f, 62f), 5.5f)));
                    }
                    case Icon.Dice:
                    {
                        var q = p - new Vector2(50f, 50f);
                        float t = 12f * Mathf.Deg2Rad;
                        q = new Vector2(q.x * Mathf.Cos(t) + q.y * Mathf.Sin(t), -q.x * Mathf.Sin(t) + q.y * Mathf.Cos(t));
                        var e = new Vector2(Mathf.Abs(q.x) - 22f, Mathf.Abs(q.y) - 22f);
                        float box = new Vector2(Mathf.Max(e.x, 0f), Mathf.Max(e.y, 0f)).magnitude + Mathf.Min(Mathf.Max(e.x, e.y), 0f) - 12f, eyes = 99f;
                        foreach (var eye in new[] { Vector2.zero, new Vector2(16f, 16f), new Vector2(-16f, -16f), new Vector2(16f, -16f), new Vector2(-16f, 16f) }) eyes = Mathf.Min(eyes, (q - eye).magnitude - 6.5f);
                        return Mathf.Max(box, -eyes);
                    }
                    // (It points at the lower left corner. All round it is a dark edge.)
                    case Icon.BrushEdge: return Mathf.Min(Line(p, new Vector2(46f, 46f), new Vector2(88f, 88f), 10f), Bristles(p) - 5f);
                    case Icon.BrushStick: return Line(p, new Vector2(46f, 46f), new Vector2(88f, 88f), 5.5f);
                    case Icon.BrushTip: return Bristles(p);
                    default: return Mathf.Min(Line(p, new Vector2(50f, 32f), new Vector2(18f, 64f), 7f), Line(p, new Vector2(50f, 32f), new Vector2(82f, 64f), 7f));
                }
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - Gap(new Vector2(x + 0.5f, y + 0.5f) * 100f / size) * size / 100f));
            tex.SetPixels32(px);
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            s.hideFlags = HideFlags.DontSave;
            return icons[icon] = s;
        }

        /// A picture of a part, taken the first time it is needed.
        Texture Picture(int of, DesignPartDef def) => pictures.TryGetValue(def.id, out var made) && made != null ? made : pictures[def.id] = Photo(of, def, 176);

        /// One piece of it, for the narrow row of folders.
        Texture Single(int of, DesignPartDef def) => pictures.TryGetValue("one " + def.id, out var made) && made != null ? made : pictures["one " + def.id] = Photo(of, def, 128, def.slot != PartSlot.Window);

        RenderTexture Photo(int of, DesignPartDef def, int size, bool one = false)
        {
            Design d;
            if (def.block || one) d = Alone(of, def, game.Colour, Design.Wood, Vector3.forward);
            else
            {
                d = new Design { kind = of, main = game.Colour, body = of == 0 ? 1 : 0 };
                d.Put(def.id, DesignParts.Several(def.slot) ? 0.5f : -1f, def.slot == PartSlot.Charm || def.id == "win-shield" ? 0f : def.slot == PartSlot.Window ? 78f : 30f);
            }
            if (one && d.parts[0].Def.slot == PartSlot.Armour) d.parts[0].n = Vector3.right;
            var v = new GameObject("part picture").AddComponent<VehicleBody>();
            v.transform.position = StagePos + new Vector3(0f, 400f, 0f);
            v.Build(d, true);
            if (def.slot != PartSlot.Body) v.hull.GetComponent<MeshRenderer>().enabled = false;
            // (Of the great ship's engine one is enough: they hang far apart.)
            if (of == 3 && def.slot == PartSlot.Moves) for (int i = 0; i < v.models.Count - 1; i++) foreach (var r in v.models[i].model.GetComponentsInChildren<Renderer>()) r.enabled = false;
            var box = new Bounds();
            bool any = false;
            foreach (var r in v.GetComponentsInChildren<Renderer>()) { if (!r.enabled || r.bounds.size.sqrMagnitude < 1e-6f) continue; if (any) box.Encapsulate(r.bounds); else box = r.bounds; any = true; }
            var cam = new GameObject("part camera").AddComponent<Camera>();
            cam.enabled = false;
            cam.allowHDR = false;
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(0.1f, box.extents.magnitude * (def.block ? 0.86f : def.slot == PartSlot.Body || def.slot == PartSlot.Moves || def.slot == PartSlot.Armour ? 0.74f : 0.86f));
            // (A window is seen from outside, right before it; there is one more on the other side.)
            bool pane = def.slot == PartSlot.Window && def.id != "win-shield";
            if (pane) cam.orthographicSize = Mathf.Max(box.extents.y, box.extents.z) * 1.3f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 30f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            // (The colour of the shelf: each stands right on it, without a box of its own.)
            var wood = UiKit.Panel;
            cam.backgroundColor = new Color(wood.r, wood.g, wood.b, 0f);
            cam.transform.rotation = def.id == "ship-fans" ? Quaternion.Euler(52f, 188f, 0f) : pane ? Quaternion.Euler(0f, 270f, 0f) : VehicleBody.Backward(def.id) ? Quaternion.Euler(16f, 318f, 0f) : Quaternion.Euler(def.block ? 24f : 18f, 222f, 0f);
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

        // ---------- What it shows ----------

        void Refresh()
        {
            var d = Design;
            var shown = Shown;
            var n = d.Numbers();
            for (int i = 0; i < bookButtons.Count; i++)
            {
                bookButtons[i].gameObject.SetActive(i <= Book.Count);
                bookButtons[i].image.color = i == slot ? UiKit.Accent : UiKit.ButtonBg;
                var t = bookButtons[i].GetComponentInChildren<Text>();
                t.text = i < Book.Count ? Book[i].name : "+ New";
                t.color = i == slot ? UiKit.AccentInk : UiKit.Ink;
            }
            int many = Mathf.Min(Design.Book, Book.Count + 1);
            At(pages, TopLeft, 16f, -82f - many * 47f, 258f, -72f);
            if (nameField.text != d.name) nameField.SetTextWithoutNotify(d.name);
            bool paints = folder == Paint;
            for (int i = 0; i < Paint; i++)
            {
                folderButtons[i].image.color = i == folder ? UiKit.Accent : Color.clear;
                if (i < Slots.Length) folderButtons[i].gameObject.SetActive(!paints);
            }
            foreach (var (b, on) in new[] { (buildButton, !paints), (folderButtons[Paint], paints) })
            {
                b.image.color = on ? UiKit.Accent : UiKit.ButtonBg;
                b.GetComponentInChildren<Text>().color = on ? UiKit.AccentInk : UiKit.Ink;
            }
            RefreshBrush();
            tileBox.gameObject.SetActive(!paints);
            paintBox.gameObject.SetActive(paints);
            foreach (var t in tiles)
            {
                t.go.SetActive(!paints && t.kind == kind && t.def.slot == Slots[folder].slot);
                bool on = shown.parts.Exists(p => p.id == t.def.id);
                t.back.color = pointed == t.def ? new Color(1f, 0.85f, 0.6f, 0.28f) : on ? new Color(1f, 0.71f, 0.18f, 0.2f) : new Color(0f, 0f, 0f, 0.001f);
                t.padlock.gameObject.SetActive(!Open_(t.def));
            }
            var words = mirrorButton.GetComponentInChildren<Text>();
            words.text = mirror ? "Mirror on" : "Mirror off";
            mirrorButton.image.color = mirror ? new Color(0.72f, 0.45f, 0.2f) : UiKit.ButtonBg;
            words.color = mirror ? UiKit.Ink : UiKit.Muted;
            foreach (var (c, ring, planks) in swatches) ring.color = Same(c, planks ? d.second : d.main) ? UiKit.Ink : Color.clear;
            undoButton.interactable = undo.Count > 0;
            redoButton.interactable = redo.Count > 0;
            foreach (var b in new[] { undoButton, redoButton }) b.transform.Find("icon").GetComponent<Image>().color = b.interactable ? UiKit.Ink : new Color(1f, 0.96f, 0.87f, 0.35f);

            about.gameObject.SetActive(pointed != null);
            if (pointed != null) (partName.text, partText.text) = (pointed.name, Open_(pointed) ? pointed.about : NoPart);

            float blocks = shown.Blocks / (float)Design.MostBlocks, parts = (shown.parts.Count - shown.Blocks) / (float)Design.MostParts, full = Mathf.Max(blocks, parts);
            UiKit.SetMeter(fullBar, full, 0f);
            fullText.text = full < 0.7f ? "" : blocks >= parts ? $"{shown.Blocks} of {Design.MostBlocks} blocks" : $"{shown.parts.Count - shown.Blocks} of {Design.MostParts} parts";
            fullBar.parent.gameObject.SetActive(!paints);
            fullText.gameObject.SetActive(!paints);

            // With the part under the cursor: how the lines would change.
            var next = n;
            if (pointed != null && !pointed.block && Open_(pointed))
            {
                var with = d.Clone();
                if (with.Built && pointed.slot == PartSlot.Body) with.parts.Find(p => p.Block).id = pointed.id; else with.Join(pointed.id);
                next = with.Numbers();
            }
            for (int i = 0; i < 6; i++)
            {
                float a = n.Bar(i), b = next.Bar(i);
                bool more = b > a + 0.004f, less = b < a - 0.004f;
                UiKit.SetMeter(bars[i], Mathf.Min(a, b), 0f);
                UiKit.SetMeter(changes[i], more || less ? Mathf.Max(a, b) : 0f, 0f);
                // (Only of the build time a longer line is a worse one.)
                changeImages[i].color = more != (i == 5) ? new Color(0.62f, 1f, 0.45f) : new Color(0.95f, 0.3f, 0.2f);
            }
            // (The shelf is only as long as it has to be.)
            int most = 0;
            foreach (var t in tiles) if (t.go.activeSelf) most = Mathf.Max(most, Mathf.RoundToInt(-((RectTransform)t.go.transform).offsetMin.y));
            float ends = paints ? brushOpen ? 396f : 600f : Mathf.Max(24f + Slots.Length * 64f, 24f + most) + 42f;
            At(shelf, TopLeft, 16f, -80f - ends, ShelfEnds - 6f, -80f);

            bool look = pointsGood || pointed != null;
            good.alpha = look ? 1f : 0.86f;
            numbers.enabled = look;
            void Strip() => At(goodBack, Vector2.zero, 0f, 0f, 254f, (kind == 3 ? 5 : 6) * 25f + (look ? 18f + 19f * numbers.text.Split('\n').Length : 8f));
            if (kind == 3)
            {
                string far = next.reach < 5f ? "It gets to the moon and back." : next.reach < 8f ? "It gets to the next planets." : next.reach < 11f ? "It gets to the last planet of all." : "It gets to other stars.";
                numbers.text = $"{far}\nRoom for {next.carries} friends.";
                Strip();
                return;
            }
            price.text = $"{next.price} shells";
            string goes = kind == 2 ? d.Hangs ? "It can hang still in the air." : next.climb < 0.45f ? "It goes round in wide bends." : next.climb < 0.75f ? "It turns well." : "It turns like a bird." : kind == 1 ? next.carries == 0 ? "Carries nobody." : next.carries == 1 ? "Carries one land vehicle." : $"Carries {next.carries} land vehicles." : next.Grade == 0 ? "Drives on gentle slopes only." : next.Grade == 1 ? "Gets over hills." : "Gets up almost anything.";
            string does = next.arm == Arm.None ? "It has no weapon." : next.Kind ? "Sends enemies home, breaks nothing." : next.arm == Arm.Smoke ? "Hides everybody near it." : next.arm == Arm.Net ? "Slows whoever it hits." : "";
            numbers.text = does == "" ? goes : $"{goes}\n{does}";
            Strip();
        }

        static bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f;

        /// The line of help: in the first minute, and when something is missing or can't be done.
        void Tell()
        {
            bool tells = said != null && clock - saidAt < 5f, wrong = tells && no;
            var on = Grabbed ?? Hover;
            string need = Design.Missing();
            tip.text = Grabbed != null && off ? OffHelp : wrong ? said : handling >= DesignHandles.Arrows ? PickedHelp : handling >= 0 ? TurnHelp : on != null && on != Picked && !on.Block ? OnHelp : tells ? said : pointed != null && !Open_(pointed) ? NoPart
                : need != null ? $"It still needs {need}." : folder == Paint ? brushOpen ? rubs ? EraserHelp : BrushHelp : PaintHelp : Picked != null ? PickedHelp : Slots[folder].slot == PartSlot.Window ? WindowHelp : Slots[folder].slot == PartSlot.Body ? BodyHelp : kind == 3 ? LastHelp : Help;
            bool lacks = need != null && tip.text.Contains(need);
            tip.color = lacks || wrong ? UiKit.Accent : UiKit.Ink;
            bool show = clock - opened < 60f || tells || lacks || Grabbed != null && off || handling >= 0 || pointed != null && !Open_(pointed);
            line.alpha = Mathf.MoveTowards(line.alpha, show ? 1f : 0f, 0.08f);
        }
    }
}

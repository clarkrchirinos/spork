using System;
using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.TribeStage;
using Spork.WarStage;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Spork.UI
{
    /// Where you build your guns: a workbench in the creators' meadow with the gun floating over it. The four types at the top, the
    /// parts (and paint) at the left, what the gun is good at at the right. A part is dragged onto the gun or clicked; on the gun it
    /// can be slid, turned, made bigger, and dragged away.
    public class GunMaker : MonoBehaviour
    {
        /// Far off over the sea, out of sight of the island.
        public static readonly Vector3 StagePos = new Vector3(1500f, 40f, 0f);
        const float GunHigh = 1.42f, GunSize = 2.4f;
        public const string Help = "Drag a part onto your gun, or click it. Drag the background to turn the gun.",
            OnHelp = "Drag to move it, scroll to change its size, drag it away to take it off.", TurnHelp = "Drag to move it, up or down to turn it, scroll to change its size, drag it away to take it off.",
            PaintHelp = "Pick a color for the wood and one for the bands.", OffHelp = "Let go to take it off.", Locked = "You haven't found this part yet. Look for it in camps and towns.";

        class Tile { public GunPartDef def; public GameObject go; public Image back, padlock; }

        WarStageGame game;
        public Canvas canvas;
        public GunBody body;
        public GunType type;
        /// The kind of parts that is open at the left (7: paint).
        public int folder;
        public const int Paint = 7;
        public Button doneButton, undoButton, randomButton, menuButton;
        public readonly List<Button> typeButtons = new List<Button>(), folderButtons = new List<Button>();
        readonly List<Image> ticks = new List<Image>();
        readonly List<Tile> tiles = new List<Tile>();
        readonly List<(Color color, Image ring, bool bands)> swatches = new List<(Color, Image, bool)>();
        readonly RectTransform[] bars = new RectTransform[6], changes = new RectTransform[6];
        readonly Image[] changeImages = new Image[6];
        Text title, numbers, tip, partName, partText;
        RectTransform tileBox, paintBox;
        Transform stage, ghost;
        Action done;
        GunPartDef held, pointed;
        float heldFor;
        GunPart hover, grabbed;
        Vector3 grabAt;
        float grabAlong, grabTurn, clock, warnUntil = -1f;
        bool off, orbiting, scrolled;
        float scrolledAt;
        public float yaw = 90f, pitch = 8f, zoom = 1f;
        readonly List<string> undo = new List<string>();
        static readonly Dictionary<string, Texture> pictures = new Dictionary<string, Texture>();

        public bool IsOpen { get; private set; }
        public GunDesign Design => game.data.war.GunOf(type);
        public GunPart Hover => hover;
        public GunPart Grabbed => grabbed;
        public GunPartDef Held => held;
        public string Tip => tip.text;
        public bool Open_(GunPartDef d) => d.start || GunParts.AllOpen || game.data.war.gunParts.Contains(d.id);

        // ---------- The screen ----------

        static RectTransform At(Component c, Vector2 anchor, float x0, float y0, float x1, float y1) => ((RectTransform)c.transform).Place(anchor, anchor, new Vector2(x0, y0), new Vector2(x1, y1));
        static readonly Vector2 TopLeft = Vector2.up, TopRight = Vector2.one, TopMid = new Vector2(0.5f, 1f), BottomMid = new Vector2(0.5f, 0f), Middle = new Vector2(0.5f, 0.5f);

        public void Init(WarStageGame g)
        {
            game = g;
            stage = new GameObject("Gun maker stage").transform;
            stage.position = StagePos;
            CreatorMeadow.Build(stage, g.skinMaterial != null ? g.skinMaterial : new Material(Shader.Find("Spork/CreatureSkin")));
            GunBody.Bench(stage, g.Colour);
            body = new GameObject("gun").AddComponent<GunBody>();
            body.transform.SetParent(stage, false);
            body.transform.localScale = Vector3.one * GunSize;
            canvas = UiKit.MakeCanvas(gameObject, 20);
            BuildScreen(canvas.transform);
            stage.gameObject.SetActive(false);
            canvas.enabled = false;
        }

        void BuildScreen(Transform root)
        {
            var types = UiKit.Box(root, "Types", UiKit.Panel, UiKit.Round);
            At(types, TopMid, -330f, -76f, 330f, -14f);
            for (int i = 0; i < 4; i++)
            {
                var t = (GunType)i;
                var b = UiKit.Btn(types.transform, t.ToString(), GunDesign.NameOf(t), 18, UiKit.ButtonBg, UiKit.Ink, () => Choose(t));
                float[] x = { 8f, 148f, 288f, 428f, 652f };
                At(b, new Vector2(0f, 0.5f), x[i], -23f, x[i + 1] - 6f, 23f);
                // (A tick on every finished one.)
                var tick = UiKit.Box(b.transform, "tick", UiKit.FillColor, Pictures.Tick);
                tick.type = Image.Type.Simple;
                tick.raycastTarget = false;
                At(tick, new Vector2(1f, 1f), -24f, -22f, -6f, -4f);
                typeButtons.Add(b);
                ticks.Add(tick);
            }
            doneButton = UiKit.Btn(root, "Done", "Go outside!", 26, UiKit.Accent, UiKit.AccentInk, Finish);
            At(doneButton, TopRight, -226f, -76f, -16f, -14f);
            undoButton = UiKit.Btn(root, "Undo", "Undo", 18, UiKit.ButtonBg, UiKit.Ink, Undo);
            At(undoButton, TopRight, -226f, -130f, -126f, -86f);
            randomButton = UiKit.Btn(root, "Surprise", "Surprise", 18, UiKit.ButtonBg, UiKit.Ink, Surprise);
            At(randomButton, TopRight, -120f, -130f, -16f, -86f);
            menuButton = UiKit.Btn(root, "Menu", "Main menu", 18, UiKit.ButtonBg, UiKit.Ink, () => { game.Save(); game.ToMenu(); });
            At(menuButton, TopLeft, 16f, -62f, 146f, -14f);

            // The shelf.
            var shelf = UiKit.Box(root, "Shelf", UiKit.Panel, UiKit.Round);
            At(shelf, TopLeft, 16f, -532f, 436f, -86f);
            for (int i = 0; i <= Paint; i++)
            {
                int n = i;
                var b = UiKit.Btn(shelf.transform, "folder " + i, i == Paint ? "Paint" : GunParts.Slots[i].name, 18, UiKit.ButtonBg, UiKit.Ink, () => OpenFolder(n));
                At(b, TopLeft, 14f, -14f - (i + 1) * 52f + 6f, 134f, -14f - i * 52f);
                folderButtons.Add(b);
            }
            tileBox = At(UiKit.Rect("tiles", shelf.transform), TopLeft, 144f, -434f, 408f, -12f);
            foreach (var def in GunParts.All)
            {
                var d = def;
                int i = GunParts.All.Where(x => x.slot == d.slot).ToList().IndexOf(d);
                var back = UiKit.Box(tileBox, d.id, UiKit.Well, UiKit.Round);
                At(back, TopLeft, i % 2 * 134f, -(i / 2 + 1) * 140f + 8f, i % 2 * 134f + 128f, -(i / 2) * 140f);
                var pic = UiKit.Rect("picture", back.transform).Fill(5f).gameObject.AddComponent<RawImage>();
                pic.texture = Picture(d);
                pic.raycastTarget = false;
                var lockImage = UiKit.Box(back.transform, "Padlock", Color.white, UiKit.Padlock);
                lockImage.type = Image.Type.Simple;
                lockImage.raycastTarget = false;
                At(lockImage, new Vector2(1f, 0f), -40f, 6f, -6f, 40f);
                var trigger = back.gameObject.AddComponent<EventTrigger>();
                void On(EventTriggerType kind, Action a) { var e = new EventTrigger.Entry { eventID = kind }; e.callback.AddListener(_ => a()); trigger.triggers.Add(e); }
                On(EventTriggerType.PointerDown, () => Pick(d));
                On(EventTriggerType.PointerEnter, () => { pointed = d; Refresh(); });
                On(EventTriggerType.PointerExit, () => { if (pointed == d) { pointed = null; Refresh(); } });
                tiles.Add(new Tile { def = d, go = back.gameObject, back = back, padlock = lockImage });
            }
            partName = UiKit.Label(tileBox, "", 19, UiKit.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
            At(partName, TopLeft, 4f, -308f, 264f, -282f);
            partText = UiKit.Label(tileBox, "", 17, UiKit.Ink, TextAnchor.UpperLeft);
            At(partText, TopLeft, 4f, -420f, 262f, -308f);

            paintBox = At(UiKit.Rect("paint", shelf.transform), TopLeft, 144f, -434f, 408f, -12f);
            for (int row = 0; row < 2; row++)
            {
                bool bands = row == 1;
                float y = -row * 212f;
                At(UiKit.Label(paintBox, bands ? "Bands" : "Wood", 19, UiKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold), TopLeft, 4f, y - 28f, 260f, y);
                var colors = new[] { bands ? game.Colour : GunDesign.Wood }.Concat(CreatureEditor.Swatches.Take(14)).ToArray();
                for (int i = 0; i < colors.Length; i++)
                {
                    var c = colors[i];
                    c.a = 1f;
                    var ring = UiKit.Box(paintBox, "swatch", Color.clear, UiKit.Circle);
                    ring.type = Image.Type.Simple;
                    At(ring, TopLeft, i % 5 * 52f, y - 84f - i / 5 * 54f, i % 5 * 52f + 50f, y - 34f - i / 5 * 54f);
                    var dot = UiKit.Btn(ring.transform, "color", "", 12, c, c, () => PaintIt(c, bands), UiKit.Circle);
                    ((RectTransform)dot.transform).Fill(5f);
                    swatches.Add((c, ring, bands));
                }
            }

            // What it is good at.
            var card = UiKit.Box(root, "Good at", UiKit.Panel, UiKit.Round);
            At(card, new Vector2(1f, 0.5f), -276f, -186f, -16f, 146f);
            title = UiKit.Label(card.transform, "", 23, UiKit.Accent, TextAnchor.MiddleLeft, FontStyle.Bold);
            At(title, TopLeft, 20f, -52f, 250f, -14f);
            for (int i = 0; i < 6; i++)
            {
                float y = -60f - i * 34f;
                At(UiKit.Label(card.transform, GunNumbers.BarNames[i], 17, UiKit.Ink), TopLeft, 20f, y - 28f, 100f, y);
                var well = UiKit.Box(card.transform, "bar", UiKit.Well, UiKit.Round);
                At(well, TopLeft, 100f, y - 22f, 242f, y - 6f);
                var change = UiKit.Box(well.transform, "change", Color.white, UiKit.Round);
                var fill = UiKit.Box(well.transform, "fill", UiKit.FillColor, UiKit.Round);
                foreach (var g in new[] { well, change, fill }) { g.raycastTarget = false; g.pixelsPerUnitMultiplier = 3f; }
                (bars[i], changes[i], changeImages[i]) = (fill.rectTransform, change.rectTransform, change);
            }
            numbers = UiKit.Label(card.transform, "", 17, UiKit.Muted, TextAnchor.UpperLeft);
            At(numbers, TopLeft, 20f, -326f, 250f, -270f);

            var line = UiKit.Box(root, "Tip", UiKit.Panel, UiKit.Round);
            At(line, BottomMid, -430f, 14f, 430f, 60f);
            line.raycastTarget = false;
            tip = UiKit.Label(line.transform, Help, 18, UiKit.Ink, TextAnchor.MiddleCenter);
            foreach (var b in root.GetComponentsInChildren<Button>(true)) b.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        /// A picture of a part, taken the first time it is needed.
        static Texture Picture(GunPartDef def) => pictures.TryGetValue(def.id, out var made) && made != null ? made : pictures[def.id] = Photo(def, 192);

        /// The same as big as you like.
        public static RenderTexture Photo(GunPartDef def, int size)
        {
            var root = new GameObject("part picture").transform;
            root.position = StagePos + new Vector3(0f, 400f, 0f);
            GunBody.Model(root, def, new GunDesign { type = GunType.Pistol, b = new Color(0.25f, 0.72f, 0.7f) });
            var box = new Bounds();
            bool any = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>()) { if (any) box.Encapsulate(r.bounds); else box = r.bounds; any = true; }
            var cam = new GameObject("part camera").AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(0.03f, box.extents.magnitude * 0.92f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 4f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.8f, 0.7f, 0.56f);
            // (Muzzles, sights and barrels are seen half from the front.)
            cam.transform.rotation = Quaternion.Euler(16f, def.slot == GunSlot.Muzzle || def.slot == GunSlot.Sight ? 148f : 112f, 0f);
            cam.transform.position = box.center - cam.transform.forward * 2f;
            var tex = new RenderTexture(size, size, 24) { name = "gun part " + def.id, antiAliasing = 4, hideFlags = HideFlags.DontSave };
            cam.targetTexture = tex;
            cam.Render();
            cam.targetTexture = null;
            CellAssets.Kill(cam.gameObject);
            root.gameObject.SetActive(false);
            CellAssets.Kill(root.gameObject);
            return tex;
        }

        // ---------- Opening and leaving ----------

        public void Open(Action whenDone)
        {
            done = whenDone;
            IsOpen = true;
            stage.gameObject.SetActive(true);
            canvas.enabled = true;
            type = (GunType)Mathf.Clamp(game.data.war.carried, 0, 3);
            undo.Clear();
            (yaw, pitch, zoom) = (90f, 8f, 1f);
            held = pointed = null;
            hover = grabbed = null;
            warnUntil = -1f;
            Rebuild();
            OpenFolder(0);
            Step(0f);
        }

        /// Out with this gun, if it can shoot.
        public void Finish()
        {
            if (!IsOpen) return;
            if (!Design.Finished) { warnUntil = clock + 4f; Step(0f); return; }
            LetGo();
            game.data.war.carried = (int)type;
            IsOpen = false;
            stage.gameObject.SetActive(false);
            canvas.enabled = false;
            game.Save();
            done?.Invoke();
        }

        public void Choose(GunType t)
        {
            LetGo();
            type = t;
            undo.Clear();
            warnUntil = -1f;
            Rebuild();
        }

        public void OpenFolder(int n) { folder = n; pointed = null; Refresh(); }

        // ---------- Changing the gun ----------

        void Remember() { undo.Add(JsonUtility.ToJson(Design)); if (undo.Count > 60) undo.RemoveAt(0); }

        public void Undo()
        {
            if (undo.Count == 0) return;
            LetGo();
            game.data.war.guns[(int)type] = JsonUtility.FromJson<GunDesign>(undo[undo.Count - 1]);
            undo.RemoveAt(undo.Count - 1);
            Rebuild();
        }

        /// Puts a part on (in the place of the one that is there).
        public bool Put(GunPartDef d, float along = 0.5f)
        {
            if (!Open_(d)) return false;
            Remember();
            Design.Put(d.id, along);
            game.noises.Play(Noise.Part);
            warnUntil = -1f;
            Rebuild();
            return true;
        }

        public void TakeOff(GunSlot slot)
        {
            if (Design.In(slot) == null) return;
            Remember();
            Design.Take(slot);
            Rebuild();
        }

        public void PaintIt(Color c, bool bands)
        {
            Remember();
            if (bands) Design.b = c; else Design.a = c;
            Rebuild();
        }

        /// A gun of any parts you have.
        public void Surprise()
        {
            LetGo();
            Remember();
            var d = Design;
            d.parts.Clear();
            foreach (var (slot, _) in GunParts.Slots)
            {
                if (!GunDesign.Needed.Any(n => n.slot == slot) && UnityEngine.Random.value < 0.25f) continue;
                var can = GunParts.All.Where(p => p.slot == slot && Open_(p)).ToList();
                var part = d.Put(can[UnityEngine.Random.Range(0, can.Count)].id, UnityEngine.Random.Range(0.3f, 0.75f));
                part.size = UnityEngine.Random.Range(0.85f, 1.2f);
            }
            d.a = UnityEngine.Random.value < 0.5f ? GunDesign.Wood : CreatureEditor.Swatches[UnityEngine.Random.Range(0, 14)];
            d.b = UnityEngine.Random.value < 0.5f ? game.Colour : CreatureEditor.Swatches[UnityEngine.Random.Range(0, 14)];
            d.a.a = d.b.a = 1f;
            Rebuild();
        }

        void Rebuild()
        {
            hover = null;
            body.Build(Design);
            Refresh();
        }

        void Refresh()
        {
            var d = Design;
            var n = d.Numbers();
            for (int i = 0; i < 4; i++)
            {
                bool on = (int)type == i;
                typeButtons[i].GetComponent<Image>().color = on ? UiKit.Accent : UiKit.ButtonBg;
                typeButtons[i].GetComponentInChildren<Text>().color = on ? UiKit.AccentInk : UiKit.Ink;
                ticks[i].gameObject.SetActive(game.data.war.GunOf((GunType)i).Finished);
                ticks[i].color = on ? UiKit.AccentInk : UiKit.FillColor;
            }
            for (int i = 0; i <= Paint; i++)
            {
                folderButtons[i].GetComponent<Image>().color = i == folder ? UiKit.Accent : UiKit.ButtonBg;
                folderButtons[i].GetComponentInChildren<Text>().color = i == folder ? UiKit.AccentInk : UiKit.Ink;
            }
            tileBox.gameObject.SetActive(folder != Paint);
            paintBox.gameObject.SetActive(folder == Paint);
            foreach (var t in tiles)
            {
                t.go.SetActive(folder != Paint && t.def.slot == GunParts.Slots[folder].slot);
                t.back.color = d.In(t.def.slot)?.id == t.def.id ? UiKit.Accent : UiKit.Well;
                t.padlock.gameObject.SetActive(!Open_(t.def));
            }
            foreach (var (c, ring, bands) in swatches) ring.color = Same(c, bands ? d.b : d.a) ? UiKit.Ink : Color.clear;
            undoButton.interactable = undo.Count > 0;

            var about = pointed ?? hover?.Def ?? (folder == Paint ? null : d.In(GunParts.Slots[folder].slot)?.Def);
            partName.text = about == null ? "" : about.name;
            partText.text = about == null ? "" : Open_(about) ? about.about : Locked;

            // With the part under the cursor: how the bars would change.
            var next = n;
            if (pointed != null && Open_(pointed)) { var with = d.Clone(); with.Put(pointed.id); next = with.Numbers(); }
            title.text = GunDesign.NameOf(type);
            for (int i = 0; i < 6; i++)
            {
                float a = n.Bar(i), b = next.Bar(i);
                bool better = b > a + 0.004f, worse = b < a - 0.004f;
                UiKit.SetMeter(bars[i], Mathf.Min(a, b), 2f);
                UiKit.SetMeter(changes[i], better || worse ? Mathf.Max(a, b) : 0f, 2f);
                changeImages[i].color = better ? new Color(0.85f, 1f, 0.7f) : new Color(0.95f, 0.35f, 0.25f);
            }
            string pellets = next.pellets > 1 ? $" ({next.pellets} at once)" : "";
            numbers.text = $"{next.shots} shots{pellets}\n{next.reload:0.0} s to reload";
        }

        static bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f;

        // ---------- The mouse ----------

        void Pick(GunPartDef d)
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

        /// Where the cursor is, in the gun's own space, on the plane through its middle.
        bool OnGun(Vector2 mouse, out Vector3 at)
        {
            var ray = game.cam.ScreenPointToRay(mouse);
            var plane = new Plane(-game.cam.transform.forward, body.transform.TransformPoint(new Vector3(0f, 0.05f, 0f)));
            at = default;
            if (!plane.Raycast(ray, out float t)) return false;
            at = body.transform.InverseTransformPoint(ray.GetPoint(t));
            return true;
        }

        bool NearGun(Vector3 at) => at.z > body.muzzle.localPosition.z * -0.2f - 0.3f && at.z < body.muzzle.localPosition.z + 0.14f && Mathf.Abs(at.y - 0.03f) < 0.24f;

        /// The part under the cursor.
        GunPart Under(Vector2 mouse)
        {
            var ray = game.cam.ScreenPointToRay(mouse);
            GunPart best = null;
            float least = float.MaxValue;
            foreach (var (part, model) in body.models)
                foreach (var f in model.GetComponentsInChildren<MeshFilter>())
                {
                    var box = f.sharedMesh.bounds;
                    box.Expand(0.008f);
                    var local = new Ray(f.transform.InverseTransformPoint(ray.origin), f.transform.InverseTransformVector(ray.direction));
                    if (!box.IntersectRay(local, out float t)) continue;
                    float far = (f.transform.TransformPoint(local.GetPoint(t)) - ray.origin).magnitude;
                    if (far < least) (least, best) = (far, part);
                }
            return best;
        }

        /// One moment of the mouse: where it is, whether it is on a panel, its button and its wheel.
        public void Mouse(Vector2 at, bool overUi, bool pressed, bool down, float wheel, Vector2 moved, float dt)
        {
            bool onGun = OnGun(at, out var p);
            if (held != null)
            {
                heldFor += dt;
                bool near = onGun && !overUi && NearGun(p);
                if (!down)
                {
                    // (A click puts it on as well.)
                    var d = held;
                    bool click = overUi && heldFor < 0.35f;
                    LetGo();
                    if (near || click) Put(d, near && GunParts.Slides(d.slot) ? AlongAt(d.slot, p.z) : 0.5f);
                    return;
                }
                if (ghost == null) { ghost = GunBody.Model(stage, held, Design); ghost.localScale = Vector3.one * GunSize; }
                ghost.gameObject.SetActive(!overUi && onGun);
                ghost.SetPositionAndRotation(body.transform.TransformPoint(p), body.transform.rotation);
                return;
            }
            if (grabbed != null)
            {
                if (!down)
                {
                    var g = grabbed;
                    bool gone = off;
                    LetGo();
                    if (gone) { Design.Take(g.Def.slot); Rebuild(); }
                    else Refresh();
                    return;
                }
                off = overUi || !onGun || !NearGun(p);
                var slot = grabbed.Def.slot;
                if (!off)
                {
                    var (from, to) = GunBody.Range(slot, GunBody.Of(type));
                    if (GunParts.Slides(slot)) grabbed.along = Mathf.Clamp01(grabAlong + (p.z - grabAt.z) / (to - from));
                    // (A little up and down is only a shaky hand.)
                    float up = p.y - grabAt.y;
                    if (GunParts.Turns(slot)) grabbed.turn = Mathf.Repeat(grabTurn + Mathf.Sign(up) * Mathf.Max(0f, Mathf.Abs(up) - 0.02f) * 900f, 360f);
                }
                body.Build(Design);
                hover = grabbed;
                if (off) foreach (var (part, model) in body.models) if (part == grabbed) model.position += onGun ? body.transform.TransformVector(p - grabAt) : Vector3.zero;
                return;
            }
            var under = overUi ? null : Under(at);
            if (under != hover) { hover = under; Refresh(); }
            if (pressed && hover != null)
            {
                Remember();
                grabbed = hover;
                (grabAt, grabAlong, grabTurn) = (p, grabbed.along, grabbed.turn);
                folder = Array.FindIndex(GunParts.Slots, s => s.slot == grabbed.Def.slot);
                Refresh();
                return;
            }
            if (pressed && !overUi) orbiting = true;
            if (!down) orbiting = false;
            if (orbiting) { yaw += moved.x * 0.3f; pitch = Mathf.Clamp(pitch - moved.y * 0.2f, -20f, 60f); }
            if (Mathf.Abs(wheel) < 0.01f || overUi) return;
            if (hover == null) { zoom = Mathf.Clamp(zoom * (wheel > 0f ? 0.93f : 1.075f), 0.6f, 1.5f); return; }
            // (One run of scrolling is one step to undo.)
            if (!scrolled || clock - scrolledAt > 0.8f) Remember();
            (scrolled, scrolledAt) = (true, clock);
            var sized = hover;
            sized.size = Mathf.Clamp(sized.size * (wheel > 0f ? 1.05f : 0.952f), GunDesign.Small, GunDesign.Big);
            body.Build(Design);
            Refresh();
        }

        float AlongAt(GunSlot slot, float z) { var (a, b) = GunBody.Range(slot, GunBody.Of(type)); return Mathf.InverseLerp(a, b, z); }

        // ---------- Every moment ----------

        public void Step(float dt)
        {
            clock += dt;
            // The gun's middle is in the middle of the screen, and it floats a little.
            float from = GunBody.Of(type).back - (Design.In(GunSlot.Stock) != null ? 0.17f : 0f), to = body.muzzle.localPosition.z;
            float rock = held != null || grabbed != null ? 0f : 1f;
            body.transform.localPosition = new Vector3(0f, GunHigh + 0.012f * Mathf.Sin(clock * 1.3f) * rock, -(from + to) * 0.5f * GunSize);
            foreach (var (part, model) in body.models)
            {
                if (part == hover && grabbed == null) PartGlow(model, 0.16f + 0.05f * Mathf.Sin(clock * 6f));
                else PartGlow(model, 0f);
            }
            // The whole gun fits between the shelf and the card, whatever the shape of the window: how much of the picture that is, and where its middle is.
            float half = Mathf.Tan(22.5f * Mathf.Deg2Rad), shape = Mathf.Max(0.5f, game.cam.aspect), size = ((RectTransform)canvas.transform).rect.width;
            float left = 448f / Mathf.Max(900f, size), right = 1f - 288f / Mathf.Max(900f, size);
            float seen = Mathf.Max(0.62f, (to - from) * GunSize) * Mathf.Lerp(0.55f, 1f, Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)));
            float far = Mathf.Max(1.45f, seen * 1.08f / (2f * half * shape * (right - left)) + 0.12f) * zoom;
            var turn = Quaternion.Euler(pitch, yaw, 0f);
            var middle = StagePos + Vector3.up * (GunHigh + 0.05f) - turn * Vector3.right * (left + right - 1f) * half * shape * far - turn * Vector3.up * far * 0.02f;
            game.cam.transform.SetPositionAndRotation(middle - turn * Vector3.forward * far, turn);
            game.cam.fieldOfView = 45f;

            bool warn = clock < warnUntil;
            tip.color = warn ? UiKit.Accent : UiKit.Ink;
            var slot = (grabbed ?? hover)?.Def.slot;
            tip.text = warn ? $"Your gun still needs {Design.Missing()}." : grabbed != null && off ? OffHelp : slot != null ? (GunParts.Turns(slot.Value) ? TurnHelp : OnHelp)
                : pointed != null && !Open_(pointed) ? Locked : folder == Paint ? PaintHelp : Help;
        }

        /// The part under the cursor breathes a little.
        static void PartGlow(Transform model, float much)
        {
            foreach (Transform piece in model) piece.localScale = Vector3.one * (1f + much * 0.35f);
        }

        void Update()
        {
            if (!IsOpen) return;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            var kb = Keyboard.current;
            if (kb != null && (kb.ctrlKey.isPressed || kb.leftCommandKey.isPressed) && kb.zKey.wasPressedThisFrame && held == null && grabbed == null) Undo();
            if (mouse == null) return;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            Mouse(mouse.position.ReadValue(), overUi, mouse.leftButton.wasPressedThisFrame, mouse.leftButton.isPressed, mouse.scroll.ReadValue().y, mouse.delta.ReadValue(), Time.unscaledDeltaTime);
        }
    }
}

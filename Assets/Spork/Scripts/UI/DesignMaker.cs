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
    /// Where you design your vehicles, boats, aircraft and the great ship: a turntable in a soft light. A vehicle is put together out of blocks, and
    /// parts go on anything that is there. What is picked can be turned and stretched. Three files: this one (opening, changing, looking at it),
    /// DesignMaker.Screen.cs (what is on the screen), DesignMaker.Mouse.cs (dragging, and the handles) and DesignMaker.Brush.cs (filling panels).
    public partial class DesignMaker : MonoBehaviour
    {
        /// Far away from the world.
        public static readonly Vector3 StagePos = new Vector3(2600f, 40f, 0f);
        const float Table = 0.2f;
        /// 0 land vehicles, 1 boats, 2 aircraft, 3 the great ship: which book is open.
        public int kind { get; private set; }
        float Size => kind == 3 ? 0.36f : kind == 2 ? 0.44f : kind == 1 ? 0.42f : 0.5f;
        float Stands => kind == 1 ? Table + 0.27f : Table;
        public const string Help = "Drag blocks and parts wherever you like. Click one to turn and stretch it. Drag the background to look round.", LastHelp = "It can fly. Press Done, and it is built by the harbor.",
            OnHelp = "Drag it anywhere, scroll to change its size, drag it away to take it off.", PickedHelp = "Pull a ring to turn it, an arrow to stretch it. Delete takes it off.", TurnHelp = "It catches at every step. Hold Shift to turn it freely.", MirrorHelp = "Mirror is on: what you do on one side is done on the other side, too.", NoMirrorHelp = "Mirror is off: a part goes only where you put it.",
            BodyHelp = "Click a hull to begin with it. Drag blocks and more hulls onto it, as you like.",
            WindowHelp = "Click a window for each one you want, up to twelve. Drag them to where they belong.", PaintHelp = "Pick a color for the paint and one for the planks.", OffHelp = "Let go to take it off.", Locked = "You don't have this part yet. New parts are found in the wrecks of those who attack you, and in their lookouts.",
            NotHere = "This one hasn't come yet. It is on its way over the sea.", FullBlocks = "Sixteen blocks are all it can carry. Take one off first.", FullParts = "Forty parts are all it can carry. Take one off first.", TooBig = "That is as big as it can be.", OneStays = "One block has to stay. Put another one on first.";
        string NoPart => kind == 3 ? NotHere : Locked;

        ModernWarGame game;
        public Canvas canvas;
        public VehicleBody body;
        /// Which design of the book it is, and the kind of parts that is open at the left (the last: paint).
        public int slot, folder;
        public static int Paint => DesignParts.Slots.Length;
        (PartSlot slot, string name)[] Slots => DesignParts.SlotsOf(kind);
        GameObject cradle, table;
        Mesh cradleMesh, tableMesh, roomMesh;
        /// Is what is put on one side on the other side, too?
        public bool mirror { get; private set; } = true;
        Transform stage;
        Action done;
        float clock, pop, opened;
        public float yaw = 215f, pitch = 14f, zoom = 1f;
        /// How far away the view is, and how high the middle of it is.
        float away, high;
        bool jump;
        readonly List<string> undo = new List<string>(), redo = new List<string>();
        /// How many things can be undone.
        public int Steps => undo.Count;

        public bool IsOpen { get; private set; }
        List<Design> Book => game.data.modern.Book(kind);
        public Design Design => Book[slot];
        Design blocky;
        /// What stands on the table: the design; or, as long as nothing was moved by hand in an older one, the same made of blocks.
        public Design Shown => Design.Built ? Design : blocky ??= VehicleBody.Blocky(Design);
        public DesignPart Hover { get; private set; }
        public DesignPart Grabbed { get; private set; }
        public DesignPart Picked { get; private set; }
        public DesignPartDef Held { get; private set; }
        public string Tip => tip.text;
        public bool Open_(DesignPartDef d) => game.Has(d);

        // ---------- The place ----------

        public void Init(ModernWarGame g)
        {
            game = g;
            stage = new GameObject("Vehicle maker stage").transform;
            stage.position = StagePos;
            // A big smooth floor, and the same soft colour all round.
            var room = new GameObject("room");
            room.transform.SetParent(stage, false);
            room.AddComponent<MeshFilter>().sharedMesh = roomMesh = Room();
            var walls = room.AddComponent<MeshRenderer>();
            walls.sharedMaterial = Sea.Look("MakerRoom");
            walls.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var w = new Works();
            w.Of(Craft.Kind.Stone, new Color(0.56f, 0.5f, 0.47f)).Round(Vector3.down * 0.3f, 64, (0f, 1.85f), (0.36f, 1.8f), (0.4f, 1.7f));
            w.Of(Craft.Kind.Iron, new Color(0.92f, 0.68f, 0.28f)).Round(Vector3.up * 0.08f, 64, (0f, 1.66f), (0.05f, 1.66f), (0.07f, 1.6f));
            w.Of(Works.Cobbles, new Color(0.78f, 0.68f, 0.55f)).Round(Vector3.up * 0.1f, 64, (0f, 1.6f), (0.1f, 1.59f), (0.1f, 0f));
            table = new GameObject("turntable");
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
            (onIt, itIs) = (new Material(Sea.Look("MakerShine")) { hideFlags = HideFlags.DontSave }, new Material(Sea.Look("MakerShine")) { hideFlags = HideFlags.DontSave });
            onIt.SetColor("_Color", new Color(1f, 0.93f, 0.75f, 0.75f));
            onIt.SetFloat("_Wide", 0.0022f);
            itIs.SetColor("_Color", new Color(1f, 0.74f, 0.2f, 1f));
            itIs.SetFloat("_Wide", 0.0034f);
            canvas = UiKit.MakeCanvas(gameObject, 20);
            BuildScreen(canvas.transform);
            stage.gameObject.SetActive(false);
            canvas.enabled = false;
        }

        /// A round floor, and a dome over it.
        static Mesh Room()
        {
            const int round = 64, up = 12;
            const float far = 60f;
            var at = new List<Vector3> { Vector3.zero };
            var tris = new List<int>();
            var rims = new List<(float r, float y)> { (2f, 0f), (6f, 0f), (14f, 0f), (30f, 0f), (far, 0f) };
            for (int i = 1; i <= up; i++) { float a = i * Mathf.PI * 0.5f / up; rims.Add((Mathf.Cos(a) * far + 0.01f, Mathf.Sin(a) * far)); }
            for (int k = 0; k < rims.Count; k++)
                for (int i = 0; i < round; i++)
                {
                    float a = i * 2f * Mathf.PI / round;
                    at.Add(new Vector3(Mathf.Cos(a) * rims[k].r, rims[k].y, Mathf.Sin(a) * rims[k].r));
                    int here = 1 + k * round + i, next = 1 + k * round + (i + 1) % round;
                    if (k == 0) tris.AddRange(new[] { 0, next, here });
                    else tris.AddRange(new[] { here - round, next - round, here, here, next - round, next });
                }
            var m = new Mesh { name = "maker's room", hideFlags = HideFlags.DontSave };
            m.SetVertices(at);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ---------- Opening and leaving ----------

        public void Open(int which, Action whenDone, int of = 0)
        {
            done = whenDone;
            kind = of;
            cradle.SetActive(kind == 1 || kind == 3);
            cradle.transform.localScale = kind == 3 ? new Vector3(0.9f, 0.86f, 0.62f) : Vector3.one;
            body.transform.localPosition = Vector3.up * Stands;
            stage.gameObject.SetActive(true);
            canvas.enabled = true;
            (yaw, pitch, zoom) = (215f, 14f, 1f);
            Held = pointed = null;
            Hover = Grabbed = Picked = null;
            folder = shelf_ = 0;
            (brushOpen, rubs) = (true, false);
            opened = clock;
            said = null;
            Furnish();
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
                firstCard = At(box, TopMid, -267f, -176f, 267f, -80f);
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
            Picked = null;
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
            Picked = null;
            if (i >= Book.Count) { i = Book.Count; Book.Add(Design.Plain(kind, game.Colour)); Book[i].name = Design.Name(new System.Random(i * 31 + game.data.map)); }
            slot = i;
            undo.Clear();
            redo.Clear();
            jump = true;
            pages.gameObject.SetActive(false);
            Rebuild();
        }

        public void OpenFolder(int n)
        {
            folder = n;
            if (n != Paint) shelf_ = n;
            // (With a brush in the hand nothing is picked.)
            else { Picked = null; Say(brushOpen ? rubs ? EraserHelp : BrushHelp : PaintHelp); }
            pointed = null;
            Refresh();
        }

        public void SetMirror(bool on) { mirror = on; Say(on ? MirrorHelp : NoMirrorHelp); Refresh(); }

        // ---------- Changing it ----------

        void Remember() { undo.Add(JsonUtility.ToJson(Design)); redo.Clear(); if (undo.Count > 60) undo.RemoveAt(0); }
        /// The same, and from now on it is made of blocks.
        void Begin()
        {
            Remember();
            if (!Design.Built) Book[slot] = Shown;
        }

        public void Undo() => Back(undo, redo);
        public void Redo() => Back(redo, undo);
        void Back(List<string> from, List<string> to)
        {
            if (from.Count == 0) return;
            LetGo();
            to?.Add(JsonUtility.ToJson(Design));
            int picked = Picked?.key ?? 0;
            Book[slot] = JsonUtility.FromJson<Design>(from[from.Count - 1]);
            from.RemoveAt(from.Count - 1);
            blocky = null;
            Picked = Shown.parts.Find(p => p.key == picked);
            Rebuild();
        }

        /// A click on a part: a whole set of it, where it usually is. (Of engines, windows and extras one more.) A click on a hull: it takes the place of
        /// the one that was there first. A click on a block: it is put on top.
        public bool Put(DesignPartDef d)
        {
            if (!Open_(d)) return false;
            if (d.block || Design.Built) { if (!PutOn(d)) return false; }
            else
            {
                Remember();
                Design.Join(d.id);
            }
            game.sounds.War("Part", game.cam.transform.position, 0.6f, 0.05f);
            Rebuild();
            return true;
        }

        bool Full(bool block, int more = 1)
        {
            if (Shown.Room(block, more)) return false;
            Say(block ? FullBlocks : FullParts, true);
            Refresh();
            return true;
        }

        bool PutOn(DesignPartDef def)
        {
            if (def.block)
            {
                if (Full(true)) return false;
                Begin();
                var made = new DesignPart { id = def.id, twin = mirror, key = Design.NextKey };
                var room = VehicleBody.RoomOfBlocks(Design);
                if (!body.Land(Design, made, new Vector3(0f, room.max.y, room.center.z), Vector3.up, p => p.Block)) VehicleBody.Seat(Design, made, new Vector3(0f, room.max.y, 0f), Vector3.up);
                Design.parts.Add(made);
                Picked = made;
                if (Bigger(room)) { Undo(); Say(TooBig, true); return false; }
                return true;
            }
            if (def.slot == PartSlot.Body)
            {
                Begin();
                var root = Root;
                var was = VehicleBody.BlockRoom(root.id);
                root.id = def.id;
                // (It has other panels.)
                root.dabs.Clear();
                Design.body = Array.IndexOf(DesignParts.BodiesOf(kind), def);
                var now = VehicleBody.BlockRoom(root.id);
                Shape_();
                // What sits on it moves over to the new one.
                var frame = VehicleBody.Frame(root);
                foreach (var p in Design.parts.Where(p => p.on == root.key && p != root).ToList())
                {
                    var q = frame.inverse.MultiplyPoint3x4(p.foot) - was.center;
                    for (int i = 0; i < 3; i++) q[i] *= now.extents[i] / Mathf.Max(0.01f, was.extents[i]);
                    var (spot, n, on) = (frame.MultiplyPoint3x4(q + now.center), p.n, p.on);
                    VehicleBody.Change(Design, p, () => { body.Land(Design, p, spot, n, x => x == root); p.on = on; });
                }
                Redrape(null);
                return true;
            }
            // A part goes where it would on a hull of that size, down onto the blocks that are there.
            var bare = new Design { kind = kind, body = Design.body, main = Design.main, second = Design.second };
            var same = Design.parts.Where(p => p.Def.slot == def.slot).ToList();
            bool joins = DesignParts.Joins(kind, def.slot);
            int each = Mathf.Max(1, DesignParts.Pieces(def)), before = DesignParts.Several(def.slot) ? same.Count : same.Count(p => p.id == def.id);
            DesignPart last = null;
            for (int i = 0; i <= Mathf.Min(before, DesignParts.MostOf(def.slot) - 1); i++) last = bare.Join(def.id);
            var pieces = last.free ? new List<DesignPart> { last } : VehicleBody.Unfold(bare, last);
            if (!joins ? !Design.Room(false, pieces.Count - same.Count) && Full(false, pieces.Count) : Full(false, pieces.Count)) return false;
            var one = VehicleBody.Blocky(new Design { kind = kind, body = Design.body, parts = pieces });
            Begin();
            var from = VehicleBody.BlockRoom(Design.Body.id);
            var to = VehicleBody.RoomOfBlocks(Design);
            foreach (var p in one.parts)
            {
                if (p.Block) continue;
                p.key = 0;
                p.on = 0;
                var spot = p.foot - from.center;
                for (int i = 0; i < 3; i++) spot[i] *= to.extents[i] / Mathf.Max(0.01f, from.extents[i]);
                if (!body.Land(Design, p, spot + to.center, p.n, x => x.Block)) p.on = Root.key;
            }
            if (!joins) foreach (var p in same) { foreach (var q in Design.parts) if (q.on == p.key && q != p) q.on = Root.key; Design.parts.Remove(p); }
            foreach (var p in one.parts)
            {
                if (p.Block) continue;
                while (Design.parts.Count(q => q.Def.slot == def.slot) >= DesignParts.MostOf(def.slot)) Remove(Design.In(def.slot));
                p.key = Design.NextKey;
                p.drape = null;
                Design.parts.Add(p);
            }
            return true;
        }

        /// The block that everything else sits on.
        DesignPart Root => Shown.parts.Find(p => p.Block && p.on == 0) ?? Shown.parts.Find(p => p.Block);

        /// Is it bigger now than it can be (and than it was)?
        bool Bigger(Bounds was)
        {
            Vector3 now = VehicleBody.RoomOfBlocks(Design).size, most = VehicleBody.Limit(kind);
            for (int i = 0; i < 3; i++) if (now[i] > most[i] && now[i] > was.size[i] + 0.001f) return true;
            return false;
        }

        /// Off, with everything that sits on it. (If it is the first block, the next one takes its place.)
        void Remove(DesignPart p)
        {
            var d = Design;
            if (p.placed && p == Root)
            {
                var next = d.parts.FindAll(q => q.Block && q.on == p.key && q != p);
                if (next.Count > 0)
                {
                    next[0].on = 0;
                    for (int i = 1; i < next.Count; i++) next[i].on = next[0].key;
                }
            }
            var gone = p.placed ? VehicleBody.On(d, p, true) : new List<DesignPart> { p };
            d.parts.RemoveAll(gone.Contains);
        }

        public void TakeOff(DesignPart p)
        {
            if (p == null) return;
            if (!Design.parts.Contains(p))
            {
                if (!Shown.parts.Contains(p)) return;
            }
            else if (!p.placed) { Remember(); Design.parts.Remove(p); Rebuild(); return; }
            if (p == Root && !Shown.parts.Exists(q => q.Block && q != p && q.on == p.key)) { Say(OneStays, true); Refresh(); return; }
            Begin();
            Remove(p);
            Rebuild();
        }

        public void PaintIt(Color c, bool planks)
        {
            Remember();
            if (planks) Design.second = c; else Design.main = c;
            Rebuild();
        }

        /// One of any parts you have, in any colours. Sometimes with a few more blocks on it.
        public void Surprise()
        {
            LetGo();
            Remember();
            Picked = null;
            var dice = new System.Random(UnityEngine.Random.Range(0, 1 << 30));
            Color Any() { var c = CreatureEditor.Swatches[dice.Next(14)]; c.a = 1f; return c; }
            string name = Design.name;
            var paint = dice.Next(2) == 0 ? game.Colour : Any();
            var d = Design.SurpriseOf(kind, dice, Open_, paint);
            if (dice.Next(3) == 0) d.second = Any();
            d.name = name;
            Book[slot] = d;
            Rebuild();
            if (dice.Next(2) == 0) return;
            Book[slot] = d = Shown;
            for (int i = dice.Next(3); i >= 0; i--)
            {
                float R(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
                var room = VehicleBody.RoomOfBlocks(d);
                bool top = dice.Next(3) > 0;
                var p = new DesignPart { id = DesignParts.Blocks[dice.Next(DesignParts.Blocks.Length)].id, twin = true, key = d.NextKey, size = R(0.4f, 0.75f) };
                p.stretch = new Vector3(R(0.8f, 1.2f), R(0.7f, 1.2f), R(0.8f, 1.5f));
                var spot = room.center + new Vector3(top ? 0f : room.extents.x, top ? room.extents.y : 0f, R(-0.7f, 0.5f) * room.extents.z);
                if (!body.Land(d, p, spot, top ? Vector3.up : Vector3.right, x => x.Block)) continue;
                d.parts.Add(p);
                if (Bigger(room)) d.parts.Remove(p);
            }
            jump = true;
            Rebuild();
        }

        void Rebuild()
        {
            Hover = null;
            blocky = null;
            pop = 1f;
            if (Picked != null && !Shown.parts.Contains(Picked)) Picked = Shown.parts.Find(p => p.key == Picked.key && p.id == Picked.id);
            Shape_();
            Refresh();
        }

        /// Draws it anew. stay: as high as this. moved: this one is somewhere else, or looks different.
        void Shape_(float? stay = null, DesignPart moved = null)
        {
            body.Build(Shown, true, stay);
            if (Redrape(moved)) body.Build(Shown, true, stay);
            body.transform.localScale = Vector3.one * Size;
            shone = null;
        }

        /// What lies on something is bent to it. Gives back whether anything was.
        bool Redrape(DesignPart moved)
        {
            bool any = false;
            var with = moved == null ? null : VehicleBody.On(Shown, moved, true);
            foreach (var p in Shown.parts) if (VehicleBody.Lies(p) && (p.drape == null || p.drape.Length == 0 || with != null && with.Contains(p))) any |= body.Drape(p);
            return any;
        }

        // ---------- Every moment ----------

        /// What shines, and how.
        string shone;
        Material onIt, itIs;
        void Shine()
        {
            var lit = Grabbed == null && Held == null && handling < 0 ? Hover : null;
            string want = (lit?.key ?? 0) + " " + (Picked?.key ?? 0);
            if (want == shone) return;
            shone = want;
            foreach (var (part, model) in body.models)
            {
                var r = model.GetComponent<MeshRenderer>();
                if (r == null) continue;
                var look = Sea.Look("Works");
                r.sharedMaterials = part == Picked ? new[] { look, itIs } : part == lit ? new[] { look, onIt } : new[] { look };
            }
        }

        public void Step(float dt)
        {
            clock += dt;
            pop = Mathf.MoveTowards(pop, 0f, dt * 3.2f);
            // It gives a little when something is put on it.
            float squash = Mathf.Sin(pop * Mathf.PI * 2f) * 0.05f * pop;
            body.transform.localScale = new Vector3(1f + squash, 1f - squash, 1f + squash) * Size;
            Shine();

            // The vehicle is in the middle of what is free beside the shelf, and about half as high as the screen.
            float half = Mathf.Tan(15f * Mathf.Deg2Rad), shape = Mathf.Max(0.5f, game.cam.aspect), wide = Mathf.Max(900f, ((RectTransform)canvas.transform).rect.width);
            float left = ShelfEnds / wide, right = 1f - 130f / wide;
            // (How far it reaches to each side, and how high it is.)
            var whole = Vector3.Scale(body.Size / body.Scale * Size, new Vector3(2f, 1f, 2f));
            float across = Mathf.Max(1.2f, new Vector2(whole.x, whole.z).magnitude);
            float middleOf = whole.y * 0.46f, far = 0f;
            var turn = Quaternion.Euler(pitch, yaw, 0f);
            // (So far away that all round it, above and below, it fits: then nothing jumps when the table is turned.)
            var level = Quaternion.Euler(Mathf.Min(pitch, 20f), 0f, 0f);
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI / 6f;
                var p = Quaternion.Inverse(level) * new Vector3(Mathf.Cos(a) * across * 0.46f, i < 12 ? whole.y * 0.5f : -whole.y * 0.5f, Mathf.Sin(a) * across * 0.46f);
                far = Mathf.Max(far, Mathf.Max(Mathf.Abs(p.x) / (half * shape * (right - left) * 0.95f), Mathf.Max(Mathf.Abs(p.y), 0.35f) / (half * 0.66f)) - p.z);
            }
            // (Never while something is dragged.)
            float k = jump ? 1f : Grabbed != null || Held != null || handling >= 0 || orbiting ? 0f : 1f - Mathf.Exp(-dt * 4.5f);
            jump = false;
            (away, high) = (Mathf.Lerp(away, far, k), Mathf.Lerp(high, middleOf, k));
            // (Wings may stick out over it.)
            float big = Mathf.Max(1f, Mathf.Max(kind == 2 ? 0f : whole.x, whole.z) / 3.4f);
            table.transform.localScale = new Vector3(big, 1f, big);
            float back = away * zoom;
            var middle = StagePos + Vector3.up * (Stands + high) - turn * Vector3.right * (left + right - 1f) * half * shape * back;
            var eye = middle - turn * Vector3.forward * back;
            eye.y = Mathf.Max(eye.y, StagePos.y + 0.35f);
            game.cam.transform.SetPositionAndRotation(eye, turn);
            game.cam.fieldOfView = 30f;
            // The light always comes from behind you, from the upper left: it is the table that is turned.
            if (game.day != null && game.day.sun != null) game.day.sun.transform.rotation = Quaternion.Euler(48f, yaw + 38f, 0f);

            ShowHandles();
            RestBrush();
            Tell();
        }

        void Update()
        {
            if (!IsOpen) return;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            var kb = Keyboard.current;
            bool free = Held == null && Grabbed == null && handling < 0;
            if (kb != null && !nameField.isFocused && free)
            {
                bool ctrl = kb.ctrlKey.isPressed || kb.leftCommandKey.isPressed;
                if (ctrl && (kb.yKey.wasPressedThisFrame || kb.zKey.wasPressedThisFrame && kb.shiftKey.isPressed)) Redo();
                else if (ctrl && kb.zKey.wasPressedThisFrame) Undo();
                if (Picked != null && (kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame)) TakeOff(Picked);
            }
            if (mouse == null) return;
            finely = kb != null && kb.shiftKey.isPressed;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            Mouse(mouse.position.ReadValue(), overUi, mouse.leftButton.wasPressedThisFrame, mouse.leftButton.isPressed, mouse.scroll.ReadValue().y, mouse.delta.ReadValue(), Time.unscaledDeltaTime);
        }

        void OnDestroy() { foreach (var o in new UnityEngine.Object[] { tableMesh, cradleMesh, roomMesh, onIt, itIs }) if (o != null) CellAssets.Kill(o); }
    }
}

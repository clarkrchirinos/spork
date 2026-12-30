using System;
using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.ModernWarStage;
using UnityEngine;

namespace Spork.UI
{
    /// The mouse in the vehicle maker: dragging blocks and parts onto each other, and the handles of what is picked.
    public partial class DesignMaker
    {
        Transform ghost;
        float heldFor, scrolledAt = -9f;
        int wheeled;
        /// How what is stretched or scrolled sits in what it is on.
        VehicleBody.Grasp grasp;
        /// Where it was pressed, and how far from there the place is where the part sits (both on the screen).
        Vector2 pressedAt, grip;
        /// Where it hung when it was last on something.
        Vector3 sat;
        /// How high the vehicle was when the dragging began.
        float ride;
        /// Has it been moved yet? Does it come straight from the shelf? Is it away from everything?
        bool off, orbiting, orbited, moving, fresh;
        /// Is it the left one of two that was picked?
        bool pickedLeft;

        Ray Local(Ray r) => new Ray(body.transform.InverseTransformPoint(r.origin) - Vector3.up * body.shape.ride, body.transform.InverseTransformVector(r.direction).normalized);
        /// From a place on the vehicle (seen from its middle) into the world.
        public Vector3 World(Vector3 at) => body.transform.TransformPoint(at + Vector3.up * body.shape.ride);
        static Vector3 Side(Vector3 v, bool left) => left ? new Vector3(-v.x, v.y, v.z) : v;

        /// What the cursor is on: where, which way is out, and what it is.
        bool On(Vector2 screen, ICollection<DesignPart> not, out Vector3 at, out Vector3 n, out DesignPart what) => body.Touch(Local(game.cam.ScreenPointToRay(screen)), not, out at, out n, out what);

        public void Pick(DesignPartDef d)
        {
            if (!Open_(d) || Held != null || Grabbed != null) return;
            Held = d;
            heldFor = 0f;
        }

        void LetGo()
        {
            Held = null;
            Grabbed = null;
            handling = DesignHandles.None;
            off = orbiting = orbited = moving = fresh = turned = false;
            grip = Vector2.zero;
            if (ghost != null) { ghost.gameObject.SetActive(false); CellAssets.Kill(ghost.gameObject); ghost = null; }
        }

        /// Goes there. Its twin (and those of what sits on it) are there as long as the mirror is on, and there is something for them to sit on.
        void Seat(DesignPart p, Vector3 at, Vector3 n, DesignPart on)
        {
            VehicleBody.Change(Design, p, () =>
            {
                p.on = on.key;
                p.twin = mirror && (on.Both || on.Central);
                VehicleBody.Seat(Design, p, at, n);
            });
            if (!p.Both && !p.Central) foreach (var q in VehicleBody.On(Design, p)) { q.twin = false; q.left = p.left; }
        }

        /// A pair becomes two, each with all that sits on it: from now on only this one of them is moved.
        void Split(DesignPart p, bool left)
        {
            if (!p.Both || mirror) return;
            var all = VehicleBody.On(Design, p, true);
            var both = all.Where(q => q.Both && q.Def.slot != PartSlot.Weapon).ToList();
            if (!Design.Room(true, both.Count(q => q.Block)) || !Design.Room(false, both.Count(q => !q.Block))) { Say(both.Exists(q => q.Block) ? FullBlocks : FullParts, true); return; }
            var keys = new Dictionary<int, int>();
            var made = new List<DesignPart>();
            int next = Design.NextKey;
            foreach (var q in all)
            {
                if (!q.Both) { if (!q.Central && q.left != left && q != p) made.Add(q); continue; }
                if (q.Def.slot != PartSlot.Weapon)
                {
                    var other = JsonUtility.FromJson<DesignPart>(JsonUtility.ToJson(q));
                    (other.twin, other.left, other.key) = (false, !left, keys[q.key] = next++);
                    other.Alone(!left);
                    made.Add(other);
                    Design.parts.Add(other);
                }
                (q.twin, q.left) = (false, left);
                q.Alone(left);
            }
            foreach (var q in made) if (keys.TryGetValue(q.on, out int k)) q.on = k;
        }

        /// What was grabbed begins to move.
        void Loosen()
        {
            int key = Grabbed.key;
            On(pressedAt, null, out var hit, out _, out _);
            Begin();
            blocky = null;
            Grabbed = Design.parts.Find(p => p.key == key);
            moving = true;
            ride = body.shape.ride;
            bool left = Grabbed.Left || Grabbed.Both && hit.x < 0f;
            Split(Grabbed, left);
            // It keeps its distance from the cursor, if the place where it sits can be seen.
            var foot = Side(Grabbed.foot, left);
            Vector2 at = game.cam.WorldToScreenPoint(World(foot));
            var with = VehicleBody.On(Design, Grabbed, true);
            grip = On(at, with, out var seen, out _, out _) && (seen - foot).magnitude < 0.3f ? pressedAt - at : Vector2.zero;
            sat = World(foot);
            (Picked, pickedLeft) = (Grabbed, left);
        }

        /// One moment of the mouse: where it is, whether it is on a panel, its button and its wheel.
        public void Mouse(Vector2 at, bool overUi, bool pressed, bool down, float wheel, Vector2 moved, float dt)
        {
            if (Brushes) { Brush(at, overUi, pressed, down, wheel, moved); return; }
            if (Held != null) { Carry(at, overUi, down, dt); return; }
            if (Grabbed != null) { Drag(at, overUi, down); if (Grabbed != null || !down) return; }
            if (handling >= 0) { Pull(at, down); return; }
            handles.hot = overUi || orbiting ? DesignHandles.None : handles.Under(at, game.cam);
            DesignPart under = null;
            if (!overUi && !orbiting && handles.hot < 0) On(at, null, out _, out _, out under);
            if (under != Hover) { Hover = under; Refresh(); }
            if (pressed && !overUi) pages.gameObject.SetActive(false);
            if (pressed && handles.hot >= 0) { Take(at); return; }
            if (pressed && Hover != null)
            {
                Grabbed = Hover;
                (moving, fresh, pressedAt) = (false, false, at);
                if (folder != Paint) folder = shelf_ = Array.FindIndex(Slots, s => s.slot == Grabbed.Def.slot);
                Refresh();
                return;
            }
            if (pressed && !overUi) { (orbiting, orbited, pressedAt) = (true, false, at); }
            if (!down)
            {
                // (A click beside everything lets go of what is picked. Turning the table doesn't.)
                if (orbiting && !orbited && Picked != null) { Picked = null; Refresh(); }
                orbiting = false;
            }
            if (orbiting) Orbit(at, moved);
            if (Mathf.Abs(wheel) < 0.01f || overUi) return;
            // (Blocks are big: the wheel is for them only when they are picked.)
            // (While it is turned on, it is for the same one, even if that gets so small that the cursor is beside it.)
            var sized = clock - scrolledAt < 0.8f ? Shown.parts.Find(p => p.key == wheeled) : handles.hot >= 0 ? Picked : Hover == null || Hover.Block && Hover != Picked ? null : Hover;
            if (sized == null) { zoom = Mathf.Clamp(zoom * (wheel > 0f ? 0.93f : 1.075f), 0.4f, 1.8f); return; }
            // (One run of scrolling is one step to undo.)
            int key = wheeled = sized.key;
            if (clock - scrolledAt > 0.8f) { Begin(); blocky = null; sized = Design.parts.Find(p => p.key == key); grasp = VehicleBody.Grasp.Of(body, Design, sized); }
            scrolledAt = clock;
            Hover = sized;
            Fitting(sized, () => grasp.Resize(Design, sized, sized.stretch, Mathf.Clamp(sized.size * (wheel > 0f ? 1.05f : 0.952f), sized.Block ? Design.SmallBlock : Design.Small, sized.Block ? Design.BigBlock : Design.Big)));
            Shape_(null, sized);
            Refresh();
        }

        void Orbit(Vector2 at, Vector2 moved)
        {
            if ((at - pressedAt).magnitude > 5f || moved.magnitude > 5f) orbited = true;
            yaw += moved.x * 0.3f;
            pitch = Mathf.Clamp(pitch - moved.y * 0.2f, 2f, 65f);
        }

        /// Something from the shelf is at the cursor.
        void Carry(Vector2 at, bool overUi, bool down, float dt)
        {
            heldFor += dt;
            var def = Held;
            bool block = def.slot == PartSlot.Body;
            Vector3 spot = default, n = default;
            DesignPart what = null;
            bool near = !overUi && On(at, null, out spot, out n, out what);
            if (near && !Shown.Room(block)) { LetGo(); Full(block); return; }
            if (near)
            {
                // It is on, and can still be moved until it is let go.
                LetGo();
                int on = what.key;
                Begin();
                blocky = null;
                ride = body.shape.ride;
                while (!block && Design.parts.Count(q => q.Def.slot == def.slot) >= DesignParts.MostOf(def.slot))
                {
                    // (There is room for only so many of a kind: the oldest goes, but not the one it is just put on.)
                    var old = Design.parts.Find(q => q.Def.slot == def.slot);
                    if (VehicleBody.On(Design, old, true).Exists(q => q.key == on)) on = Root.key;
                    Remove(old);
                }
                var it = new DesignPart { id = def.id, twin = mirror, key = Design.NextKey };
                Design.parts.Add(it);
                Seat(it, spot, n, Design.parts.Find(q => q.key == on));
                Grabbed = Picked = it;
                pickedLeft = spot.x < 0f;
                (moving, fresh) = (true, true);
                sat = World(spot);
                folder = shelf_ = Array.FindIndex(Slots, x => x.slot == def.slot);
                game.sounds.War("Part", game.cam.transform.position, 0.6f, 0.05f);
                Shape_(ride, it);
                Refresh();
                Hover = it;
                if (!down) { LetGo(); Shape_(); }
                return;
            }
            if (!down)
            {
                // (A click puts it on as well.)
                bool click = overUi && heldFor < 0.35f;
                LetGo();
                if (click) Put(def);
                return;
            }
            if (ghost == null)
            {
                ghost = new GameObject("held").transform;
                ghost.SetParent(stage, false);
                ghost.gameObject.AddComponent<VehicleBody>().Build(Alone(kind, def, Design.main, Design.second, game.cam.transform.position - body.transform.position), true, 0f);
                ghost.localScale = Vector3.one * Size;
            }
            ghost.gameObject.SetActive(!overUi);
            // (Its middle is at the cursor.)
            var middle = Vector3.zero;
            int many = 0;
            foreach (var r in ghost.GetComponentsInChildren<Renderer>()) if (r.bounds.size.sqrMagnitude > 0f) { middle += r.bounds.center; many++; }
            var ray = game.cam.ScreenPointToRay(at);
            var ahead = game.cam.transform.forward;
            if (many > 0) ghost.position += ray.GetPoint(Vector3.Dot(World(Vector3.zero) - ray.origin, ahead) / Vector3.Dot(ray.direction, ahead)) - middle / many;
        }

        /// One part, or one block, and nothing else. (What lies flat is turned to who looks.)
        static Design Alone(int kind, DesignPartDef def, Color main, Color second, Vector3 toward)
        {
            var d = new Design { kind = kind, main = main, second = second };
            var p = new DesignPart { id = def.id, key = 1 };
            VehicleBody.Seat(d, p, Vector3.zero, def.slot == PartSlot.Window || def.slot == PartSlot.Armour ? new Vector3(toward.x, 0f, toward.z).normalized : Vector3.up);
            d.parts.Add(p);
            return d;
        }

        void Drag(Vector2 at, bool overUi, bool down)
        {
            if (!down)
            {
                var g = Grabbed;
                var (gone, back, was) = (off, fresh, moving);
                bool left = !was && On(pressedAt, null, out var hit, out _, out _) && hit.x < 0f;
                LetGo();
                // (Never let go on it: it is as if it had stayed on the shelf.)
                if (gone && back) { Back(undo, null); return; }
                if (gone) { Remove(g); Picked = null; Rebuild(); return; }
                // A click picks it.
                if (!was) (Picked, pickedLeft) = (g, g.Left || g.Both && left);
                else { Shape_(); pop = 0.6f; }
                Refresh();
                return;
            }
            if (!moving)
            {
                if ((at - pressedAt).magnitude < 6f) return;
                // (The first block carries all others: dragging it turns the table.)
                if (Grabbed == Root) { Grabbed = null; (orbiting, orbited) = (true, true); return; }
                Loosen();
            }
            var with = VehicleBody.On(Design, Grabbed, true);
            var kept = Keep();
            // (Where it is held, or at least where the cursor is.)
            var hold = at - grip;
            if (!On(hold, with, out _, out _, out _)) hold = at;
            bool on = !overUi && On(hold, with, out _, out _, out _), were = off;
            if (on)
            {
                On(hold, with, out var spot, out var n, out var what);
                var room = VehicleBody.RoomOfBlocks(Design);
                bool left = spot.x < 0f;
                Seat(Grabbed, spot, n, what);
                if (Bigger(room)) { kept(); Say(TooBig, true); }
                else { sat = World(spot); pickedLeft = left; }
            }
            off = !on;
            Shape_(ride, Grabbed);
            Hover = Grabbed;
            if (off)
            {
                // It hangs on the cursor.
                var ray = game.cam.ScreenPointToRay(at - grip);
                var ahead = game.cam.transform.forward;
                var by = ray.GetPoint(Vector3.Dot(sat - ray.origin, ahead) / Vector3.Dot(ray.direction, ahead)) - sat;
                foreach (var (part, model) in body.models) if (with.Contains(part)) model.position += by;
            }
            if (were != off) Refresh();
        }

        // ---------- The handles ----------

        public DesignHandles handles { get; private set; }
        /// Which one is pulled: 0 to 2 a ring, 3 to 5 an arrow.
        int handling = DesignHandles.None;
        public int Handling => handling;
        /// (Shift is held: it turns freely.) Has anything been changed yet?
        public bool finely;
        bool turned;
        Vector2 pulledFrom, along;
        Vector3 firstWay, lastWay, turning, pivot;
        float whole, applied, dots, reach;
        Vector3 stretchWas;

        void ShowHandles()
        {
            if (Picked == null || Grabbed != null || Held != null || folder == Paint) { handles.Hide(); return; }
            var turn = Quaternion.Euler(Picked.lean);
            bool left = LeftNow;
            var half = body.HalfOf(Picked);
            float wide = Mathf.Max(half.x, Mathf.Max(half.y, half.z)) * 1.12f * Size;
            Vector3 Way(Vector3 v) => Side(turn * v, left);
            handles.Show(game.cam, World(Side(body.Pivot(Picked), left)), Way(Vector3.right), Way(Vector3.up), Way(Vector3.forward), handling >= 0 ? handles.radius : wide, Flat(Picked), handling >= 0, Picked.on == 0 ? Vector3.zero : body.transform.rotation * Side(Picked.n, left));
            handles.hot = handling >= 0 ? handling : handles.hot;
        }
        static bool Flat(DesignPart p) => p.Def.slot == PartSlot.Window || p.Def.slot == PartSlot.Armour;
        bool LeftNow => Picked.Left || Picked.Both && pickedLeft;

        void Take(Vector2 at)
        {
            handling = handles.hot;
            (pulledFrom, turned, whole, applied) = (at, false, 0f, 0f);
            ride = body.shape.ride;
            var cam = game.cam;
            pivot = handles.middle;
            if (handling < DesignHandles.Arrows)
            {
                turning = handles.axes[handling];
                // Along the ring; or, if it is seen from its edge, as far as the mouse goes along it.
                var see = (cam.transform.position - pivot).normalized;
                bool open = Mathf.Abs(Vector3.Dot(see, turning)) > 0.3f;
                along = Vector2.zero;
                if (open) { firstWay = lastWay = Hand(at); return; }
                var to = Vector3.Cross(turning, see).normalized * handles.radius;
                Vector2 px = cam.WorldToScreenPoint(pivot + to) - cam.WorldToScreenPoint(pivot);
                along = px.normalized;
                dots = Mathf.Max(8f, px.magnitude);
                return;
            }
            int i = handling - DesignHandles.Arrows;
            var way = handles.axes[i] * handles.side[i];
            Vector2 metre = cam.WorldToScreenPoint(pivot + way * 0.1f) - cam.WorldToScreenPoint(pivot);
            along = metre.normalized;
            dots = Mathf.Max(8f, metre.magnitude * 10f) * Size;
            stretchWas = Picked.stretch;
            reach = Mathf.Max(0.12f, body.HalfOf(Picked)[i]);
            // (Away from what it sits on only its outer end moves: that is where the arrow is.)
            if (Picked.on != 0 && Mathf.Abs(Vector3.Dot(Quaternion.Euler(Picked.lean) * (i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward), Picked.n)) > 0.5f) reach *= 2f;
        }
        /// Which way from the middle the mouse is, on the flat that the ring lies in.
        Vector3 Hand(Vector2 at)
        {
            var ray = game.cam.ScreenPointToRay(at);
            float down = Vector3.Dot(ray.direction, turning);
            return Mathf.Abs(down) < 1e-4f ? lastWay : ray.GetPoint(Vector3.Dot(pivot - ray.origin, turning) / down) - pivot;
        }

        void Pull(Vector2 at, bool down)
        {
            if (!down)
            {
                bool any = turned;
                LetGo();
                if (any) { Shape_(); Refresh(); return; }
                // (Only clicked, not pulled: then what is below it is meant.)
                if (On(at, null, out var hit, out _, out var what)) { (Picked, pickedLeft) = (what, what.Left || what.Both && hit.x < 0f); Refresh(); }
                return;
            }
            // Nothing is changed until it is really pulled.
            void First_()
            {
                if (turned) return;
                turned = true;
                int key = Picked.key;
                bool left = LeftNow;
                Begin();
                blocky = null;
                Picked = Design.parts.Find(p => p.key == key);
                Split(Picked, left);
                pickedLeft = left;
                if (handling >= DesignHandles.Arrows) grasp = VehicleBody.Grasp.Of(body, Design, Picked);
            }
            if (handling < DesignHandles.Arrows)
            {
                if (along != Vector2.zero) whole = Vector2.Dot(at - pulledFrom, along) / dots * Mathf.Rad2Deg;
                else { var now = Hand(at); whole += Vector3.SignedAngle(lastWay, now, turning); lastWay = now; }
                float want = finely ? whole : Mathf.Round(whole / 15f) * 15f;
                if (Mathf.Abs(want - applied) < 0.05f) return;
                First_();
                // (Seen in the mirror it turns the other way round.)
                bool left = LeftNow;
                var by = Quaternion.AngleAxis((want - applied) * (left ? -1f : 1f), Side(turning, left));
                if (Fitting(Picked, () => VehicleBody.Turn(Design, Picked, by))) applied = want;
            }
            else
            {
                int i = handling - DesignHandles.Arrows;
                float k = Mathf.Max(0.05f, (reach + Vector2.Dot(at - pulledFrom, along) / dots) / reach);
                if (!turned && Mathf.Abs(k - 1f) < 0.01f) return;
                First_();
                var stretch = stretchWas;
                stretch[i] = Mathf.Clamp(stretchWas[i] * k, Design.Least, Design.Most);
                if (i == 2 && VehicleBody.Rolls(Design, Picked)) stretch.y = stretch.z;
                if (stretch == Picked.stretch) return;
                Fitting(Picked, () => grasp.Resize(Design, Picked, stretch, Picked.size));
            }
            Shape_(ride, Picked);
        }

        /// Does it, unless the vehicle would be bigger than it can be. Then it stays as it was.
        bool Fitting(DesignPart p, Action act)
        {
            var kept = Keep();
            var room = VehicleBody.RoomOfBlocks(Design);
            act();
            if (!Bigger(room)) return true;
            kept();
            Say(TooBig, true);
            return false;
        }

        /// Remembers how everything stands, to put it back.
        Action Keep()
        {
            var was = Design.parts.Select(p => (p, p.at, p.lean, p.stretch, p.foot, p.n, p.spin, p.size, p.on, p.twin, p.left)).ToList();
            return () => { foreach (var w in was) (w.p.at, w.p.lean, w.p.stretch, w.p.foot, w.p.n, w.p.spin, w.p.size, w.p.on, w.p.twin, w.p.left) = (w.at, w.lean, w.stretch, w.foot, w.n, w.spin, w.size, w.on, w.twin, w.left); };
        }
    }
}

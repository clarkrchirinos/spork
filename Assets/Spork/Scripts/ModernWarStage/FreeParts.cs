using System;
using System.Collections.Generic;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Parts that go anywhere: a piece of a set (one wheel, one wing, one engine) is drawn as it always was, and then put where it was
    /// dragged to. Everything here is for the right side; the left one is the same in a mirror (see Works.Twin).
    public partial class VehicleBody
    {
        // ---------- One piece of a set ----------

        /// Only one piece of a set is drawn now, without what holds it in its old place.
        static bool one;
        static readonly float[] Right = { 1f }, Both = { 1f, -1f };
        static float[] Sides => one ? Right : Both;
        static IEnumerable<T> Some<T>(IList<T> all) { for (int i = 0; i < (one ? Mathf.Min(1, all.Count) : all.Count); i++) yield return all[i]; }

        static DesignPart SetOf(DesignPart p, float size) => new DesignPart { id = p.id, size = size };

        /// How it is put on: it stays upright beside the hull, stands out from it, or trails behind.
        enum Fit { Upright, Out, Trail }
        static Fit FitOf(Design d, DesignPart p) => p.Def.slot == PartSlot.Tail ? Fit.Trail : p.Def.slot == PartSlot.Wings || p.Def.slot == PartSlot.Deck && d.Ship || p.id == "sails" ? Fit.Out : Fit.Upright;

        static float RollOf(DesignPart m)
        {
            float s = m.size;
            return m.id switch { "wheels" => 0.42f * s, "bigwheels" => 0.76f * Mathf.Lerp(1f, s, 0.7f), "tracks" => 0.4f * s, "ballwheels" => 0.52f * s, "starwheels" => 0.7f * Mathf.Lerp(1f, s, 0.7f), "hover" => 0.36f, _ => 1.1f * Mathf.Lerp(1f, s, 0.6f) };
        }
        static float FreeTrack(DesignPart p) => 2.5f * p.size;

        /// Where the first piece of a set is, and how it is turned there: up is away from the hull if it stands out.
        static Matrix4x4 Old(Shape s, Design d, DesignPart p)
        {
            Matrix4x4 At(Vector3 v) => Matrix4x4.Translate(v);
            Matrix4x4 Out(Vector3 v, Vector3 up) => Matrix4x4.TRS(v, Quaternion.LookRotation(Vector3.forward, new Vector3(up.x, up.y, 0f)), Vector3.one);
            float k = p.size, wide = s.Wide(0.55f) * 0.8f, y = s.ride + (Balloon(s.body) ? 0.02f : 0.1f), z = 0.12f;
            float top = s.On(0.5f, 0f).y;
            switch (p.Def.slot)
            {
                case PartSlot.Engine: return At(s.On(0.5f, 0f));
                case PartSlot.Tail: return At(TailRoot(s));
                case PartSlot.Deck: return d.Ship ? At(s.On(TowerAt(s), 0f)) : At(V(0f, top, p.id == "nest" ? -0.45f : p.id == "ferry" ? -0.23f : p.id == "cart" ? -0.1f : -0.35f));
                case PartSlot.Moves:
                    if (d.Boat)
                        return p.id switch
                        {
                            "oars" => At(s.On(Rowers[0], 52f) + Vector3.up * (Bulwark + 0.05f)), "paddles" => At(PaddleHub(s, p, 1f)), "screws" => At(Screw(s, p, 1f)), "boat-fan" => At(FanHub(s, k)),
                            "sternwheel" => At(SternHub(s, k)), "sails" => At(s.On(0.5f, 0f)), _ => At(JetsOf(d, p, s)[0].at)
                        };
                    if (d.Air) return p.id == "air-jets" || p.id == "air-rocket" ? At(JetsOf(d, p, s)[0].at) : p.id == "air-glow" ? At(GlowAt(s, k)) : At(Airscrews(s, p)[0].at);
                    return Matrix4x4.identity;
                case PartSlot.Wings:
                    switch (p.id)
                    {
                        case "feathers": return Out(FeatherRoot(s, 1f), Vector3.right);
                        case "twowings": return Out(V(wide, y + 0.36f, z), Vector3.right);
                        case "threewings": return Out(V(wide, y + 0.44f, z), Vector3.right);
                        case "deltawings": return Out(V(wide * 0.7f, y, z - 0.25f), Vector3.right);
                        case "ringwing": { float ry = Mathf.Min((wide + 1.2f * k) * 0.56f, 0.95f * k); return At(V(0f, Mathf.Max(s.ride + 0.18f, ry + 0.16f) - ry - 0.12f, z)); }
                        case "ship-fans": return Out(s.On(0.52f, 62f, -0.05f), s.Away(0.52f, 62f));
                        case "ship-leaves": return At(s.On(0.62f, 0f, -0.1f));
                        case "ship-moons": return At(s.On(0.66f, 0f, -0.1f));
                        case "ship-fins": return At(s.On(0.3f, 0f, -0.1f));
                        case "ship-panels": return Out(s.On(0.52f, 66f, -0.05f), V(Mathf.Cos(14f * Mathf.Deg2Rad), Mathf.Sin(14f * Mathf.Deg2Rad), 0f));
                        case "ship-ring": { float r = 2.25f * Mathf.Lerp(1f, k, 0.6f); return At(V(0f, Mathf.Max(s.ride - 1.72f, 0.26f) - 0.3f, 0.95f)); }
                        default: return Out(V(wide, y, z), Vector3.right);
                    }
                default: return Matrix4x4.identity;
            }
        }

        /// What of a piece stands still, in its old place.
        static void Still(Works w, DesignPart p, Shape s, Design d)
        {
            switch (p.Def.slot)
            {
                case PartSlot.Engine: w.at = Matrix4x4.Translate(s.On(0.5f, 0f)) * Matrix4x4.Scale(Vector3.one * p.size); Thing(w, p.Def.Model, d); w.at = Matrix4x4.identity; break;
                case PartSlot.Tail: Tail(w, p, s, d); break;
                case PartSlot.Deck: if (d.Ship) ShipTower(w, p, s, d); else Middle(w, p.id, p.size, s, d); break;
                case PartSlot.Wings: if (d.Ship) ShipSails(w, p, s, d); else Wings(w, p, s, d); break;
                case PartSlot.Moves:
                    if (d.Boat) Rig(w, s, p, d);
                    else if (d.Air) Holds(w, s, p, d);
                    else if (p.id == "bigwheels") Guard(w, Vector3.zero, RollOf(p), d);
                    else if (p.id == "tracks") { float r = RollOf(p), len = FreeTrack(p); TrackFrame(w, 0f, r, len, d); }
                    break;
            }
        }

        /// What of it moves, round its own middle. False: nothing.
        static bool Moves(Works w, DesignPart p, Shape s, Design d, float high)
        {
            var slot = p.Def.slot;
            if (p.id == "feathers") { Feather(w, 1f, p.size, d); return true; }
            if (slot != PartSlot.Moves) return false;
            if (d.Ship) { Pod(w, p, d); return true; }
            if (d.Boat) { if (p.id == "boat-jets" || p.id == "boat-rocket" || p.id == "sails") return false; Driven(w, p, d); return true; }
            if (d.Air) { var all = Airscrews(s, p); if (all.Length == 0) return false; Airscrew(w, all[0].r, Blades(p.id), d); return true; }
            if (p.id == "tracks") Chain(w, RollOf(p), FreeTrack(p), 0); else Roller(w, p, high, d);
            return true;
        }

        /// A wheel, a pad or a leg of a land vehicle.
        static void Roller(Works w, DesignPart p, float high, Design d)
        {
            float r = RollOf(p);
            if (p.id == "legs") Leg(w, high, d); else if (p.id == "hover") Hover(w, r, d); else if (p.id == "ballwheels" || p.id == "starwheels") WheelMore(w, p.id, r, d); else Wheel(w, r, p.id == "bigwheels", d);
        }

        static readonly Dictionary<string, Bounds> rooms = new Dictionary<string, Bounds>();
        /// How much room a piece takes, seen from its own place.
        static Bounds RoomOf(Shape s, Design d, DesignPart p)
        {
            if (p.Def.slot == PartSlot.Moves && d.kind == 0)
            {
                float r = RollOf(p);
                if (p.id == "legs") return new Bounds(Vector3.zero, Vector3.one * 0.3f);
                if (p.id == "tracks") return new Bounds(V(0f, r, 0f), V(0.62f, 2f * r, FreeTrack(p)));
                return p.id == "hover" ? new Bounds(V(0f, 0.03f, 0f), V(0.96f, 0.36f, 0.96f)) : new Bounds(Vector3.zero, V(Broad(r, p.id) * 2f + 0.16f, r * 2f, r * 2f));
            }
            string key = d.kind + "/" + s.body + "/" + p.id;
            if (!rooms.TryGetValue(key, out var room))
            {
                var q = SetOf(p, 1f);
                var w = new Works();
                bool was = one;
                one = true;
                try
                {
                    var home = Old(s, d, q).inverse;
                    w.under = home;
                    if (q.Def.slot == PartSlot.Weapon || q.Def.slot == PartSlot.Charm) { w.at = Matrix4x4.Scale(Vector3.one * (d.Air ? AirArms : 1f)); Thing(w, q.Def.Model, d); w.at = Matrix4x4.identity; }
                    else
                    {
                        Still(w, q, s, d);
                        w.under = home * Matrix4x4.Translate(home.inverse.GetColumn(3));
                        Moves(w, q, s, d, 1f);
                    }
                }
                finally { one = was; }
                rooms[key] = room = w.Room();
            }
            return new Bounds(room.center * p.size, room.size * p.size);
        }

        // ---------- Where it goes ----------

        /// Where a free part is on the right side: on the flat end or the side of the hull, and which way is out there.
        static (Vector3 at, Vector3 n) Spot(Shape s, DesignPart p)
        {
            if (p.placed) return (p.foot + Vector3.up * s.ride, p.n);
            float a = Mathf.Abs(p.turn);
            if (p.face == 0 || !s.HasFace(p.face)) { float t = p.face == 0 ? p.T : p.face == 1 ? 0.04f : 0.96f; return (s.On(t, a), s.Away(t, a)); }
            float end = p.face - 1f;
            return (Vector3.Lerp(s.Middle(end), s.On(end, a), p.along), p.face == 1 ? Vector3.back : Vector3.forward);
        }
        static Matrix4x4 New(Shape s, Design d, DesignPart p)
        {
            if (p.placed) return Matrix4x4.TRS(p.at + Vector3.up * s.ride, Quaternion.Euler(p.lean), p.stretch * (p.id == "ship-ring" ? 0.6f : 1f));
            var (at, n) = Spot(s, p);
            bool back = n.z < -0.9f, front = n.z > 0.9f;
            var fit = FitOf(d, p);
            if (fit == Fit.Trail) return Matrix4x4.TRS(at, front ? Quaternion.Euler(0f, 180f, 0f) : back ? Quaternion.identity : Quaternion.Euler(0f, 0f, -Mathf.Abs(p.turn)), Vector3.one);
            if (fit == Fit.Out)
            {
                // (Near the middle of the hull it stands straight out, however the hull is bent.)
                n = new Vector3(n.x, n.y, n.z * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.85f, Mathf.Abs(n.z)))).normalized;
                var ahead = Vector3.ProjectOnPlane(Vector3.forward, n);
                return Matrix4x4.TRS(at - n * 0.05f, Quaternion.LookRotation(ahead.sqrMagnitude > 1e-3f ? ahead : Vector3.up, n), Vector3.one * (p.id == "ship-ring" ? 0.6f : 1f));
            }
            bool arm = p.id == "oars" || p.id == "legs";
            // (Oars and legs reach out to where the hull ends; a ram behind looks backward, and fire in front goes forward.)
            var turn = arm && (back || front) ? Quaternion.Euler(0f, back ? 90f : -90f, 0f) : back && p.Def.arm == Arm.Ram || front && Backward(p.id) ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            if (arm) return Matrix4x4.TRS(at + n * 0.08f, turn, Vector3.one);
            var room = RoomOf(s, d, p);
            var e = room.extents;
            float far = new Vector3(n.x * e.x, n.y * e.y, n.z * e.z).magnitude;
            return Matrix4x4.TRS(at + n * (far + (n.y > 0.75f ? -0.05f : d.Ship ? 0.14f : 0.04f)) - turn * room.center, turn, Vector3.one);
        }
        /// From its old place in the set to where it is now.
        static Matrix4x4 Moved(Shape s, Design d, DesignPart p) => New(s, d, p) * Old(s, d, SetOf(p, p.size)).inverse;

        /// Extras stand out from the hull; what hangs or burns stays upright, if it isn't below it.
        static Quaternion ExtraTurn(Shape s, DesignPart p)
        {
            var n = Spot(s, p).n;
            var ahead = Vector3.ProjectOnPlane(Vector3.forward, n);
            return Upright(p.Def.Model) && n.y > -0.3f ? Quaternion.identity : Quaternion.LookRotation(ahead.sqrMagnitude > 1e-3f ? ahead : Vector3.up, n);
        }

        /// How far down it reaches (as high as s stands).
        static float Lowest(Shape s, Design d, DesignPart p)
        {
            if (p.Def.slot == PartSlot.Window || p.Def.slot == PartSlot.Armour) return Spot(s, p).at.y - (p.Def.Model == "quills" ? 0.72f : 0.3f) * p.size;
            var m = p.Def.slot == PartSlot.Charm ? Matrix4x4.TRS(Spot(s, p).at, ExtraTurn(s, p), Vector3.one) : New(s, d, p);
            var b = RoomOf(s, d, p);
            float low = float.MaxValue;
            for (int i = 0; i < 8; i++) low = Mathf.Min(low, m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, V(i % 2 * 2 - 1, i / 2 % 2 * 2 - 1, i / 4 * 2 - 1))).y);
            return low;
        }
        /// How high the middle of the hull has to be for it: a land vehicle stands on its wheels, the others over whatever hangs lowest.
        static float RideFor(Shape s, Design d, DesignPart p)
        {
            if (d.kind != 0) return 0.1f - Lowest(s, d, p);
            if (p.Def.slot != PartSlot.Moves) return 0.1f - Lowest(s, d, p);
            float hub = New(s, d, p).GetColumn(3).y;
            return (p.id == "legs" ? 0.95f * RollOf(p) : p.id == "tracks" ? 0.05f : RollOf(p)) - hub;
        }

        // ---------- Drawing it ----------

        /// All of a free part that stands still, on every side it is on.
        static void Free(Works w, DesignPart p, Shape s, Design d)
        {
            var from = w.Here;
            one = true;
            try { Piece(w, p, s, d); }
            finally { one = false; (w.under, w.at) = (Matrix4x4.identity, Matrix4x4.identity); }
            var to = w.Here;
            if (p.Both) w.Twin(from); else if (p.Left) w.Flip(from);
            Dabs(w, p, from.vert, to.vert, 0, 1f);
            if (p.Both) Dabs(w, p, to.vert, w.Here.vert, 0, -1f);
        }

        /// Where the numbers of the panels of a part begin: what of it moves (or shoots), and the blades of an engine. What stands still begins at 0.
        const int Moving = 1000, Blading = 2000;
        /// Numbers the panels of what was drawn of a part, and gives those their colour that were filled with the brush.
        static void Dabs(Works w, DesignPart p, int from, int to, int first, float side, int repeat = 0)
        {
            int on = p.Both ? side < 0f ? -1 : 1 : 0;
            w.Mark(from, to, first, on, repeat, p.dabs == null || p.dabs.Count == 0 ? null : n => p.Filled(n, on));
        }

        /// Without the rods that hold things: they always go into what is below. (To see how deep the thing itself is in it.)
        public static bool Bare;

        static void Piece(Works w, DesignPart p, Shape s, Design d)
        {
            var slot = p.Def.slot;
            var (at, n) = Spot(s, p);
            if (p.placed && slot is PartSlot.Body or PartSlot.Window or PartSlot.Armour or PartSlot.Charm)
            {
                var stands = Matrix4x4.TRS(p.at + Vector3.up * s.ride, Quaternion.Euler(p.lean), slot == PartSlot.Body || slot == PartSlot.Charm ? p.stretch * p.size * (slot == PartSlot.Charm && d.Air ? AirArms : 1f) : p.stretch);
                var from = w.Here;
                if (slot == PartSlot.Body)
                {
                    // (A hull is drawn whole, not only a half of it.)
                    one = false;
                    try { Block(w, p.id, d); } finally { one = true; }
                }
                else Copied(w, $"{p.id} {p.size} {s.body} {d.main} {d.second}", w =>
                {
                    if (slot == PartSlot.Charm) Thing(w, p.Def.Model, d);
                    else if (slot == PartSlot.Window) Window(w, new DesignPart { id = p.id, size = p.size }, new Shape(s, 0f, 1f), d);
                    else Armour(w, p.Def.Model, p.size, new Shape(s, p.Def.Model switch { "quills" => 94.5f, "shields" => 106f, _ => 112f }, 0.42f), d);
                });
                (w.under, w.at) = (Matrix4x4.identity, Matrix4x4.identity);
                if (Lies(p)) w.Bend(from, Bent(p));
                w.Shift(from, stands);
                return;
            }
            bool end = p.face != 0 && s.HasFace(p.face);
            if (slot == PartSlot.Window)
            {
                var q = new DesignPart { id = p.id, size = p.size, along = end ? 0.5f : p.face == 0 ? p.along : p.face - 1f, turn = end ? 0f : Mathf.Abs(p.turn) };
                Window(w, q, end ? new Shape(s, p, 0.5f, 0f, 1f) : s, d);
                return;
            }
            if (slot == PartSlot.Armour) { Armour(w, p.Def.Model, p.size, new Shape(s, p, 0.5f, p.Def.Model switch { "quills" => 94.5f, "shields" => 106f, _ => 112f }, 0.42f), d); return; }
            if (slot == PartSlot.Charm)
            {
                w.at = Matrix4x4.TRS(at, ExtraTurn(s, p), Vector3.one * p.size * (d.Air ? AirArms : 1f));
                Thing(w, p.Def.Model, d);
                return;
            }
            if (slot != PartSlot.Weapon)
            {
                w.under = Moved(s, d, p);
                Still(w, SetOf(p, p.size), s, d);
                (w.under, w.at) = (Matrix4x4.identity, Matrix4x4.identity);
            }
            if (Bare || FitOf(d, p) != Fit.Upright || p.id == "oars" || n.y > 0.75f) return;
            // What holds it.
            var hub = p.id == "legs" ? at + n * 0.08f : New(s, d, p).MultiplyPoint3x4(RoomOf(s, d, p).center);
            float r = d.Ship ? 0.11f * p.size : d.Air ? 0.055f : 0.075f;
            w.Of(Craft.Kind.Iron, Iron).Rod(at - n * 0.25f, hub, r * 1.15f, r, 9);
            w.Of(Craft.Kind.Iron, Brass).Ball(at, Vector3.one * r * 2f, 10, 7);
        }

        static Quaternion Mirrored(Quaternion q) => new Quaternion(q.x, -q.y, -q.z, q.w);

        /// What of the free parts moves: each is a thing of its own.
        void FreeMovers(string key, Shape s, Design d, bool apart)
        {
            for (int i = 0; i < d.parts.Count; i++)
            {
                var p = d.parts[i];
                if (!p.free || p.Def == null || p.Def.slot == PartSlot.Weapon) continue;
                if (p.Def.slot != PartSlot.Moves && p.id != "feathers") continue;
                var q = SetOf(p, p.size);
                var m = Moved(s, d, p);
                var home = m.MultiplyPoint3x4(Old(s, d, q).GetColumn(3));
                float high = Mathf.Max(0.25f, home.y / (p.placed ? p.stretch.y : 1f));
                // (How it stands is told to the thing itself; how it is stretched is in its mesh.)
                var stood = m.rotation;
                var wide = Matrix4x4.identity;
                if (p.placed)
                {
                    var old = Old(s, d, q).rotation;
                    stood = Quaternion.Euler(p.lean) * Quaternion.Inverse(old);
                    wide = Matrix4x4.Rotate(old) * Matrix4x4.Scale(p.stretch) * Matrix4x4.Rotate(Quaternion.Inverse(old));
                }
                string mine = p.placed && apart ? KeyOf(p) : key + "free" + i;
                Mesh Drawn(string what, bool flip, Action<Works> draw) => Mesh(mine + what + (flip ? "left" : ""), w => { one = true; try { draw(w); } finally { one = false; } if (p.placed) w.Shift((0, 0), wide); if (flip) w.Flip((0, 0)); Dabs(w, p, 0, w.Here.vert, Moving, flip ? -1f : 1f, p.id == "tracks" ? 2 : 0); });
                foreach (float side in p.Sides)
                {
                    bool flip = side < 0f;
                    Mesh[] links = null;
                    Mesh mesh;
                    if (p.id == "tracks") { links = new Mesh[Phases]; for (int c = 0; c < Phases; c++) { int n = c; links[c] = Drawn("chain" + c, flip, w => Chain(w, RollOf(p), FreeTrack(p), n)); } mesh = links[0]; }
                    else mesh = Drawn("moves", flip, w => Moves(w, q, s, d, high));
                    if (mesh.vertexCount == 0) continue;
                    var turn = flip ? Mirrored(stood) : stood;
                    var t = Put(p.id, mesh, new Vector3(home.x * side, home.y, home.z), d.Boat || d.Air ? hull : null);
                    t.localRotation = turn;
                    var mover = new Mover { t = t, id = p.id, side = side, turn = (i * 0.37f + (flip ? 0.5f : 0f)) % 1f, rest = t.localPosition, stand = turn, wing = p.id == "feathers", roll = d.kind == 0 ? RollOf(p) * (Rolls(d, p) ? p.stretch.y : 1f) : 0f, links = links, len = FreeTrack(p) };
                    if (d.Ship) (_, mover.mouth, mover.wide) = PodsAt(s, q);
                    if (p.placed) { mover.mouth *= p.stretch.y; mover.wide *= Mathf.Max(p.stretch.x, p.stretch.z); }
                    movers.Add(mover);
                    if (apart) models.Add((p, t));
                }
            }
        }

        void FreeFlames(string key, Shape s, Design d, DesignPart p, bool apart)
        {
            if (p.Def.slot != PartSlot.Moves && p.Def.slot != PartSlot.Engine) return;
            var q = SetOf(p, p.size);
            var all = JetsOf(d, q, s);
            bool blades = p.id == "fan" || p.id == "turbine";
            if (all.Count == 0 && !blades) return;
            var m = Moved(s, d, p);
            var under = apart ? models.Find(x => x.part == p).model ?? hull : hull;
            foreach (float side in p.Sides)
            {
                Vector3 Here(Vector3 v) { v = m.MultiplyPoint3x4(v); v.x *= side; return v; }
                for (int i = 0; i < (p.Def.slot == PartSlot.Moves ? 1 : all.Count); i++)
                {
                    if (all.Count == 0) break;
                    var t = Put("flame", Flame(), Here(all[i].at), under);
                    t.localRotation = side < 0f ? Mirrored(m.rotation) : m.rotation;
                    jets.Add(new Jet { t = t, r = all[i].r, len = all[i].len });
                }
                if (!blades) continue;
                bool fan = p.id == "fan";
                var spin = Put("blades", Mesh((p.placed && apart ? KeyOf(p) : key + d.parts.IndexOf(p)) + "blades" + side, w => { Airscrew(w, fan ? 0.6f : 0.33f, fan ? 4 : 8, d); Dabs(w, p, 0, w.Here.vert, Blading, side); }), Here(s.On(0.5f, 0f) + (fan ? V(0f, 0.84f, -0.08f) : V(0f, 0.52f, 0.36f)) * p.size), under);
                spin.localScale = Vector3.one * p.size;
                spinners.Add(spin);
                if (apart) blades_.Add((p, spin));
            }
        }

        /// The free ones roll, row and walk like the others, each from where it stands.
        void FreeTurn()
        {
            foreach (var m in movers)
            {
                if (m.stand == null) continue;
                if (m.links != null)
                {
                    float whole = 2f * (m.len - 2f * m.roll) + 2f * Mathf.PI * m.roll, each = whole / Mathf.RoundToInt(whole / 0.27f);
                    m.t.GetComponent<MeshFilter>().sharedMesh = m.links[(int)Mathf.Repeat(gone / each * Phases, Phases) % Phases];
                    continue;
                }
                Quaternion turn;
                float on = gone == 0f ? 0f : 1f;
                switch (m.id)
                {
                    case "hover": continue;
                    case "legs":
                    {
                        float k = Mathf.Repeat(gone / 1.5f + m.turn, 1f), swing = (k < 0.5f ? 1f - 4f * k : 4f * k - 3f) * on, lift = k < 0.5f ? 0f : Mathf.Sin((k - 0.5f) * 2f * Mathf.PI) * on;
                        turn = Quaternion.Euler(0f, -swing * 20f, lift * 17f);
                        break;
                    }
                    case "oars": { float k = Mathf.Repeat(gone / 1.9f - m.turn * 0.1f, 1f) * 2f * Mathf.PI; turn = Quaternion.Euler(0f, Mathf.Cos(k) * 24f * on, 6f - Mathf.Sin(k) * 11f * on); break; }
                    case "boat-fan": turn = Quaternion.Euler(0f, 0f, gone * 300f); break;
                    case "screws": turn = Quaternion.Euler(0f, 0f, gone * 260f); break;
                    case "sternwheel":
                    case "paddles": turn = Quaternion.Euler(gone / 0.6f * Mathf.Rad2Deg, 0f, 0f); break;
                    default: turn = Quaternion.Euler(gone / Mathf.Max(0.1f, m.roll) * Mathf.Rad2Deg + m.turn * 360f, 0f, 0f); break;
                }
                m.t.localRotation = m.stand.Value * (m.side < 0f ? Mirrored(turn) : turn);
            }
        }
        void FreeWhirl()
        {
            foreach (var m in movers)
            {
                if (m.stand == null) continue;
                float beat = Mathf.Sin(whirled * 6.5f), rest = 1f - whirls;
                var turn = m.wing ? Quaternion.Euler(0f, rest * 38f, beat * 24f * whirls + 7f - rest * 16f) : Quaternion.Euler(0f, 0f, whirled * 1150f + m.turn * 360f);
                m.t.localRotation = m.stand.Value * (m.side < 0f ? Mirrored(turn) : turn);
            }
        }

        // ---------- For the maker ----------

        /// Where a free part sits, seen from the vehicle; side: 1 right, -1 left.
        public Vector3 PlaceOf(DesignPart p, float side) { var at = Spot(shape, p).at; return new Vector3(at.x * side, at.y, at.z); }

        /// The pieces that a set consists of, each about where it was.
        public static List<DesignPart> Unfold(Design d, DesignPart p)
        {
            var all = new List<DesignPart>();
            var s = new Shape(d);
            void Add(float t, float turn, int face = 0, float along = 0f) => all.Add(new DesignPart { id = p.id, size = p.size, free = true, twin = true, face = s.HasFace(face) ? face : 0, along = face != 0 && s.HasFace(face) ? along : Mathf.InverseLerp(DesignPart.Rear, 1f - DesignPart.Rear, t), turn = turn });
            float Z(float z) => z / s.len + 0.5f;
            var def = p.Def;
            switch (def.slot)
            {
                case PartSlot.Charm:
                case PartSlot.Window: Add(Mathf.Lerp(0.07f, 0.93f, p.along), Mathf.Abs(p.turn) > 9f ? p.turn : 0f); break;
                case PartSlot.Engine: Add(Mathf.Lerp(0.07f, 0.93f, p.along), 0f); break;
                case PartSlot.Weapon: if (def.arm == Arm.Ram) Add(0.97f, 0f, 2, 0f); else Add(Mathf.Lerp(0.1f, 0.9f, p.along), 0f); break;
                case PartSlot.Armour: foreach (float t in new[] { 0.29f, 0.71f }) Add(t, Mathf.Abs(Down(s, 112f))); break;
                case PartSlot.Tail: Add(0.03f, 0f, 1, 0f); break;
                case PartSlot.Deck: Add(d.Ship ? TowerAt(s) : Z(p.id == "cart" ? -0.1f : p.id == "ferry" ? -0.23f : -0.35f), 0f); break;
                case PartSlot.Wings:
                    switch (p.id)
                    {
                        case "ringwing": Add(0.54f, 0f); break;
                        case "ship-fans": Add(0.52f, 62f); break;
                        case "ship-leaves": foreach (float t in new[] { 0.62f, 0.82f, 0.1f }) Add(t, 0f); break;
                        case "ship-ring": Add(0.65f, 0f); break;
                        case "ship-moons": foreach (float t in new[] { 0.66f, 0.13f }) Add(t, 0f); break;
                        case "ship-panels": Add(0.52f, 72f); break;
                        case "ship-fins": foreach (float a in new[] { 0f, 58f, 106f }) Add(0.3f, a); break;
                        default: Add(0.54f, 84f); break;
                    }
                    break;
                case PartSlot.Moves:
                    if (d.Ship) { foreach (var at in PodsAt(s, p).at) Add(Z(at.z), 92f); break; }
                    if (d.kind == 0) { foreach (float t in p.id == "tracks" ? new[] { 0.5f } : Along(p.id)) Add(t, p.id == "legs" ? 92f : 116f); break; }
                    switch (p.id)
                    {
                        case "oars": foreach (float t in Rowers) Add(t, 52f); break;
                        case "paddles": Add(PaddleAt, 84f); break;
                        case "sails": Add(0.5f, 0f); break;
                        case "screws": Add(0.04f, 120f, 1, 0.7f); break;
                        case "boat-jets": Add(0.12f, 34f); break;
                        case "boat-rocket":
                        case "boat-fan": Add(0.13f, 0f); break;
                        case "sternwheel": Add(0.03f, 90f, 1, 0f); all[0].turn = 0f; break;
                        case "puller": Add(0.97f, 0f, 2, 0f); break;
                        case "pushers": Add(0.2f, 88f); break;
                        case "twirlers":
                        case "turbines": Add(0.78f, 88f); Add(0.52f, 88f); break;
                        case "ringfans": Add(0.54f, 86f); break;
                        case "air-jets": Add(0.4f, 88f); break;
                        case "air-rocket": Add(0.3f, 0f); break;
                        default: Add(0.43f, 86f); break;
                    }
                    break;
            }
            return all;
        }
    }
}

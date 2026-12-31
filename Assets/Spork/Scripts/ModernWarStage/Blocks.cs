using System;
using System.Collections.Generic;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Vehicles that are put together out of blocks: plain shapes, and whole hulls as big blocks. A block, and every part that is put
    /// on one by hand, keeps its own place, turn and size (DesignPart.placed). As with free parts, all of it is for the right side;
    /// the left one is the same in a mirror.
    public partial class VehicleBody
    {
        // ---------- The shapes ----------

        static int BodyOf(DesignPartDef hull)
        {
            for (int kind = 0; kind < DesignParts.Kinds; kind++)
            {
                int i = Array.IndexOf(DesignParts.BodiesOf(kind), hull);
                if (i >= 0) return i + kind * 20;
            }
            return 0;
        }

        /// A box with round edges (soft: 1 is a ball, nearly 0 a sharp box).
        static void Pillow(Works w, Vector3 half, float soft, int round = 32, int rings = 18)
        {
            static float Pow(float a, float k) => Mathf.Sign(a) * Mathf.Pow(Mathf.Abs(a), k);
            w.Skin(round, rings, (u, v) =>
            {
                float a = u * 2f * Mathf.PI, b = Mathf.Lerp(-0.5f, 0.5f, v) * Mathf.PI, c = v < 1e-5f || v > 0.99999f ? 0f : Pow(Mathf.Cos(b), soft);
                return new Vector3(half.x * c * Pow(Mathf.Cos(a), soft), half.y * c * Pow(Mathf.Sin(a), soft), half.z * Pow(Mathf.Sin(b), soft));
            }, _ => Vector3.zero);
        }

        /// A ring of a round rod, lying flat.
        static void Loop(Works w, Vector3 mid, float wide, float thick, int round = 32, int tube = 8)
        {
            Vector3 On(float v) => mid + new Vector3(Mathf.Cos(v * 2f * Mathf.PI) * wide, 0f, Mathf.Sin(v * 2f * Mathf.PI) * wide);
            w.Skin(tube, round, (u, v) =>
            {
                float a = u * 2f * Mathf.PI;
                var way = new Vector3(Mathf.Cos(v * 2f * Mathf.PI), 0f, Mathf.Sin(v * 2f * Mathf.PI));
                return On(v) + way * Mathf.Cos(a) * thick + Vector3.up * Mathf.Sin(a) * thick;
            }, On);
        }

        static readonly Dictionary<string, Works> drawn = new Dictionary<string, Works>();
        /// Drawn once, and copied from then on.
        static void Copied(Works w, string key, Action<Works> draw)
        {
            if (!drawn.TryGetValue(key, out var made))
            {
                if (drawn.Count > 400) drawn.Clear();
                draw(made = new Works());
                drawn[key] = made;
            }
            w.Add(made);
        }
        /// One block round its own middle, as big as it is by itself. (Drawn once in each colour, and copied.)
        static void Block(Works w, string id, Design d)
        {
            if (!DesignParts.Of(id).block) { Copied(w, $"{id} {d.kind} {d.main} {d.second}", x => Draw(x, id, d)); return; }
            // (Plain ones are drawn once for all colours.)
            if (!drawn.TryGetValue(id, out var made)) { Draw(made = new Works(), id, strange); drawn[id] = made; }
            w.Add(made, PaintsOf(strange), PaintsOf(d));
        }
        static readonly Design strange = new Design { main = new Color(0.91f, 0.07f, 0.13f), second = new Color(0.09f, 0.83f, 0.17f) };
        static Color[] PaintsOf(Design d)
        {
            var all = new[] { d.main, d.second, Color.Lerp(d.second, Pale, 0.45f), Color.Lerp(d.main, Cream, 0.7f) };
            // (As a corner has it.)
            for (int i = 0; i < all.Length; i++) all[i] = new Works().Of(Craft.Kind.Painted, all[i]).Now;
            return all;
        }
        static void Draw(Works w, string id, Design d)
        {
            Color main = d.main, wood = d.second, pale = Color.Lerp(d.second, Pale, 0.45f), cream = Color.Lerp(d.main, Cream, 0.7f);
            var was = w.under;
            void Lying(Action draw) { w.under = was * Matrix4x4.Rotate(Quaternion.Euler(90f, 0f, 0f)); draw(); w.under = was; }
            switch (id)
            {
                case "block-ball":
                    w.Of(Craft.Kind.Painted, main).Ball(Vector3.zero, Vector3.one * 0.6f, 28, 18);
                    w.Of(Craft.Kind.Iron, Brass);
                    Loop(w, Vector3.zero, 0.597f, 0.028f);
                    break;
                case "block-egg":
                    w.Of(Craft.Kind.Painted, main).Skin(28, 24, (u, v) =>
                    {
                        float b = Mathf.Lerp(-0.4999f, 0.4999f, v) * Mathf.PI, z = Mathf.Sin(b), r = Mathf.Cos(b) * 0.56f * (1f - 0.17f * z), a = u * 2f * Mathf.PI;
                        return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z * 0.88f);
                    }, _ => Vector3.zero);
                    w.Of(Craft.Kind.Iron, Brass);
                    Lying(() => Loop(w, V(0f, -0.2f, 0f), 0.565f, 0.028f));
                    break;
                case "block-box":
                    w.Of(Craft.Kind.Painted, main);
                    Pillow(w, V(0.55f, 0.5f, 0.55f), 0.24f);
                    w.Of(Craft.Kind.Iron, Brass);
                    foreach (float x in Both) foreach (float y in Both) foreach (float z in Both) w.Ball(V(x * 0.445f, y * 0.4f, z * 0.445f), Vector3.one * 0.105f, 9, 6);
                    break;
                case "block-long":
                    w.Of(Craft.Kind.Wood, wood);
                    Pillow(w, V(0.52f, 0.42f, 1.15f), 0.2f);
                    w.Of(Craft.Kind.Painted, main);
                    foreach (float z in Both) { w.under = was * Matrix4x4.Translate(V(0f, 0f, z * 0.66f)); Pillow(w, V(0.55f, 0.45f, 0.15f), 0.2f, 28, 8); }
                    w.under = was;
                    break;
                case "block-barrel":
                    Lying(() =>
                    {
                        w.Of(Craft.Kind.Wood, wood).Lathe(V(0f, -0.8f, 0f), 26, (0f, 0.43f), (0.25f, 0.51f), (0.53f, 0.56f), (0.8f, 0.575f), (1.07f, 0.56f), (1.35f, 0.51f), (1.6f, 0.43f));
                        w.Of(Craft.Kind.Wood, pale).Round(V(0f, 0.76f, 0f), 26, (0f, 0.43f), (0.02f, 0.42f));
                        w.at = Matrix4x4.Rotate(Quaternion.Euler(180f, 0f, 0f));
                        w.Round(V(0f, 0.76f, 0f), 26, (0f, 0.43f), (0.02f, 0.42f));
                        w.at = Matrix4x4.identity;
                        w.Of(Craft.Kind.Iron, Brass);
                        foreach (float y in Both) { Loop(w, V(0f, y * 0.79f, 0f), 0.435f, 0.03f); Loop(w, V(0f, y * 0.36f, 0f), 0.555f, 0.026f); }
                    });
                    break;
                case "block-cone":
                    w.Of(Craft.Kind.Painted, main).Lathe(V(0f, -0.6f, 0f), 28, (0f, 0.6f), (0.3f, 0.47f), (0.6f, 0.335f), (0.9f, 0.2f), (1.08f, 0.115f), (1.16f, 0.06f), (1.19f, 0f));
                    w.at = Matrix4x4.Rotate(Quaternion.Euler(180f, 0f, 0f));
                    w.Of(Craft.Kind.Painted, main).Round(V(0f, 0.59f, 0f), 28, (0f, 0.6f), (0.01f, 0.59f));
                    w.at = Matrix4x4.identity;
                    w.Of(Craft.Kind.Iron, Brass);
                    Loop(w, V(0f, -0.57f, 0f), 0.592f, 0.034f);
                    Loop(w, V(0f, 0.3f, 0f), 0.203f, 0.024f, 20);
                    break;
                case "block-wedge":
                {
                    // (It gets lower toward the front.)
                    Vector3 a = V(-0.55f, -0.4f, -0.7f), b = V(0.55f, -0.4f, -0.7f), c = V(0.55f, 0.4f, -0.7f), e = V(-0.55f, 0.4f, -0.7f), f = V(-0.55f, -0.4f, 0.7f), g = V(0.55f, -0.4f, 0.7f), h = V(0.55f, -0.24f, 0.7f), i = V(-0.55f, -0.24f, 0.7f);
                    w.Of(Craft.Kind.Painted, main).Flat(Vector3.zero, e, c, h, i);
                    foreach (var side in new[] { new[] { a, b, c, e }, new[] { f, g, h, i }, new[] { a, b, g, f }, new[] { a, e, i, f }, new[] { b, c, h, g } }) w.Of(Craft.Kind.Painted, main).Flat(Vector3.zero, side);
                    w.Of(Craft.Kind.Iron, Brass);
                    foreach (var (p, q) in new[] { (e, c), (c, h), (h, i), (i, e) }) { w.Rod(p, q, 0.034f, -1f, 7); w.Ball(p, Vector3.one * 0.05f, 8, 6); }
                    break;
                }
                case "block-dome":
                    w.Of(Craft.Kind.Painted, main).Skin(32, 14, (u, v) =>
                    {
                        float b = Mathf.Lerp(0f, 0.4999f, v) * Mathf.PI, a = u * 2f * Mathf.PI;
                        return new Vector3(Mathf.Cos(a) * Mathf.Cos(b) * 0.7f, Mathf.Sin(b) * 0.66f - 0.33f, Mathf.Sin(a) * Mathf.Cos(b) * 0.7f);
                    }, _ => V(0f, -0.33f, 0f));
                    w.at = Matrix4x4.Rotate(Quaternion.Euler(180f, 0f, 0f));
                    w.Of(Craft.Kind.Painted, main).Round(V(0f, 0.32f, 0f), 32, (0f, 0.7f), (0.01f, 0.69f));
                    w.at = Matrix4x4.identity;
                    w.Of(Craft.Kind.Iron, Brass);
                    Loop(w, V(0f, -0.31f, 0f), 0.695f, 0.036f, 36);
                    break;
                case "block-ring":
                    w.Of(Craft.Kind.Painted, main);
                    Loop(w, Vector3.zero, 0.62f, 0.17f, 40, 14);
                    w.Of(Craft.Kind.Painted, cream);
                    for (int k = 0; k < 6; k++)
                    {
                        float a = k * 60f * Mathf.Deg2Rad;
                        w.at = Matrix4x4.TRS(V(Mathf.Cos(a) * 0.62f, 0f, Mathf.Sin(a) * 0.62f), Quaternion.Euler(0f, -k * 60f, 0f) * Quaternion.Euler(90f, 0f, 0f), Vector3.one);
                        Loop(w, Vector3.zero, 0.172f, 0.022f, 14, 6);
                        w.at = Matrix4x4.identity;
                    }
                    break;
                case "block-plank":
                    w.Of(Craft.Kind.Wood, wood);
                    Pillow(w, V(0.7f, 0.075f, 1f), 0.16f, 28, 14);
                    w.Of(Craft.Kind.Iron, Brass);
                    foreach (float x in Both) foreach (float z in Both) w.Ball(V(x * 0.56f, 0.07f, z * 0.84f), V(0.05f, 0.03f, 0.05f), 8, 5);
                    break;
                default:
                {
                    var def = DesignParts.Of(id);
                    if (def == null) return;
                    int body = BodyOf(def);
                    var like = body / 20 == d.kind ? d : new Design { kind = body / 20, main = d.main, second = d.second, name = d.name };
                    Hull(w, like, new Shape(body));
                    break;
                }
            }
        }

        // ---------- How big they are ----------

        /// The corners of a block by itself, and the room it takes.
        static readonly Dictionary<string, (Vector3[] at, Bounds room)> corners = new Dictionary<string, (Vector3[], Bounds)>();
        static (Vector3[] at, Bounds room) CornersOf(string id)
        {
            if (corners.TryGetValue(id, out var c)) return c;
            var w = new Works();
            Block(w, id, new Design { kind = DesignParts.Of(id).block ? 0 : BodyOf(DesignParts.Of(id)) / 20 });
            // (Only those that are farthest out, whichever way one looks: they are asked for all the time.)
            var all = w.Points();
            var far = new HashSet<Vector3>();
            const int ways = 220;
            for (int i = 0; i < ways; i++)
            {
                float y = 1f - (i + 0.5f) * 2f / ways, r = Mathf.Sqrt(1f - y * y), a = i * 2.39996f, best = float.MinValue;
                var way = i < 6 ? new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back }[i] : new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                var most = all[0];
                foreach (var p in all) { float d = p.x * way.x + p.y * way.y + p.z * way.z; if (d > best) (best, most) = (d, p); }
                far.Add(most);
            }
            return corners[id] = (new List<Vector3>(far).ToArray(), w.Room());
        }
        public static Bounds BlockRoom(string id) => CornersOf(id).room;

        static readonly Dictionary<string, float> volumes = new Dictionary<string, float>();
        /// How much there is in a block by itself, in cubic metres (about).
        public static float Volume(string id)
        {
            if (volumes.TryGetValue(id, out float v)) return v;
            var def = DesignParts.Of(id);
            if (def.block)
            {
                var b = BlockRoom(id).size;
                v = b.x * b.y * b.z * id switch { "block-ball" or "block-egg" => 0.52f, "block-barrel" => 0.7f, "block-cone" => 0.26f, "block-wedge" => 0.6f, "block-dome" => 0.52f, "block-ring" => 0.35f, _ => 0.95f };
            }
            else
            {
                int body = BodyOf(def);
                for (int i = 0; i < 40; i++) { var c = At(body, (i + 0.5f) / 40f); v += c.wide * (c.up + c.down) * Mathf.Lerp(2f, 1.57f, c.edge) * Long(body) / 40f; }
            }
            return volumes[id] = v;
        }

        /// How a placed one stands, seen from the vehicle's middle (the right one of two).
        public static Matrix4x4 Frame(DesignPart p) => Matrix4x4.TRS(p.at, Quaternion.Euler(p.lean), p.Block ? p.stretch * p.size : p.stretch);

        /// The room of all blocks, on both sides, seen from the vehicle's middle.
        public static Bounds RoomOfBlocks(Design d)
        {
            var b = new Bounds();
            bool any = false;
            void Add(Vector3 q) { if (any) b.Encapsulate(q); else (b, any) = (new Bounds(q, Vector3.zero), true); }
            foreach (var p in d.parts)
            {
                if (!p.Block) continue;
                var m = Frame(p);
                foreach (var c in CornersOf(p.id).at) { var q = m.MultiplyPoint3x4(c); if (!p.Left) Add(q); if (p.Left || p.Both) Add(new Vector3(-q.x, q.y, q.z)); }
            }
            return b;
        }

        /// How far down a placed one reaches, seen from the vehicle's middle.
        static float LowestPlaced(Shape s, Design d, DesignPart p)
        {
            float low = float.MaxValue;
            var m = Frame(p);
            if (p.Block) { foreach (var c in CornersOf(p.id).at) low = Mathf.Min(low, m.m10 * c.x + m.m11 * c.y + m.m12 * c.z + m.m13); return low; }
            if (p.Def.slot == PartSlot.Window || p.Def.slot == PartSlot.Armour)
            {
                // (Round its rim, bent as it is.)
                var bent = Bent(p);
                float wide = (p.Def.slot == PartSlot.Window ? 0.45f : 0.74f) * p.size;
                for (int i = 0; i < 12; i++) low = Mathf.Min(low, m.MultiplyPoint3x4(bent(V(Mathf.Cos(i * 0.5236f) * wide, 0f, Mathf.Sin(i * 0.5236f) * wide))).y - 0.04f);
                // (A windshield stands up from there.)
                if (p.id == "win-shield") low = Mathf.Min(low, m.MultiplyPoint3x4(V(0f, 0.5f * p.size, 0f)).y - 0.04f);
                return p.Def.Model == "quills" ? Mathf.Min(low, p.foot.y - 0.72f * p.size) : low;
            }
            var b = RoomOf(s, d, p);
            for (int i = 0; i < 8; i++) low = Mathf.Min(low, m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, V(i % 2 * 2 - 1, i / 2 % 2 * 2 - 1, i / 4 * 2 - 1))).y);
            return low;
        }

        /// While something is dragged in the maker the vehicle stays as high as it was.
        static float? held;
        /// How high the middle of something made of blocks is: over the ground on its wheels, or as deep in the water as it should be.
        static float RideOfPlaced(Shape s, Design d)
        {
            if (held.HasValue) return held.Value;
            if (d.Boat)
            {
                var room = RoomOfBlocks(d);
                float line = float.MaxValue;
                foreach (var p in d.parts) if (p.Block && !p.Def.block) line = Mathf.Min(line, p.at.y);
                float deep = Mathf.Min(0.7f, room.size.y * 0.42f);
                return -(line < float.MaxValue ? line : room.min.y + deep);
            }
            float high = float.MinValue;
            foreach (var p in d.parts)
            {
                if (p.Def == null || !p.placed) continue;
                if (d.kind == 0 && p.Def.slot == PartSlot.Moves)
                {
                    float tall = p.id == "tracks" ? 0.05f : (p.id == "legs" ? 0.95f : 1f) * RollOf(p) * p.stretch.y;
                    high = Mathf.Max(high, tall - p.at.y);
                }
                else high = Mathf.Max(high, (d.Ship && p.Block ? 0.6f : 0.1f) - LowestPlaced(s, d, p));
            }
            return high == float.MinValue ? 0.6f : high;
        }

        /// How long it is, how wide it is there, and how high its middle is, whether it is a hull or made of blocks. (In its own metres.)
        public float Long_ => design.Built ? blocks.size.z : shape.len;
        public float WideAt(float t) => design.Built ? blocks.extents.x : shape.Wide(t);
        Bounds blocks;

        // ---------- Putting them somewhere ----------

        /// Which way a placed one stands by itself on something whose outside is n there. (How the player has turned it comes on top.)
        static Quaternion Stance(Design d, DesignPart p, Vector3 n)
        {
            Quaternion Out(Vector3 up)
            {
                var ahead = Vector3.ProjectOnPlane(Vector3.forward, up);
                return Quaternion.LookRotation(ahead.sqrMagnitude > 1e-3f ? ahead : Vector3.up, up);
            }
            if (p.Def.slot == PartSlot.Body) return p.id == "block-cone" || p.id == "block-dome" ? Out(n) : p.id == "block-ring" ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
            if (p.Def.slot == PartSlot.Armour || p.id == "win-long" || p.id == "win-shield") return Out(n);
            if (p.Def.slot == PartSlot.Window)
            {
                var up = Vector3.ProjectOnPlane(Vector3.up, n);
                return Quaternion.LookRotation(up.sqrMagnitude < 0.12f ? Vector3.ProjectOnPlane(Vector3.forward, n) : up, n);
            }
            if (p.Def.slot == PartSlot.Charm) return Upright(p.Def.Model) && n.y > -0.3f ? Quaternion.identity : Out(n);
            bool back = n.z < -0.9f, front = n.z > 0.9f;
            var fit = FitOf(d, p);
            if (fit == Fit.Trail) return front ? Quaternion.Euler(0f, 180f, 0f) : back ? Quaternion.identity : Quaternion.Euler(0f, 0f, -Mathf.Atan2(n.x, n.y) * Mathf.Rad2Deg);
            if (fit == Fit.Out) return Out(new Vector3(n.x, n.y, n.z * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.85f, Mathf.Abs(n.z)))).normalized);
            if (p.id == "oars" || p.id == "legs") return back || front ? Quaternion.Euler(0f, back ? 90f : -90f, 0f) : Quaternion.identity;
            return back && p.Def.arm == Arm.Ram || front && Backward(p.id) ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
        }

        /// The place of its own middle, when it touches at its foot.
        static Vector3 Beside(Shape s, Design d, DesignPart p, Quaternion turn)
        {
            var slot = p.Def.slot;
            Vector3 foot = p.foot, n = p.n;
            if (slot == PartSlot.Body)
            {
                var room = BlockRoom(p.id);
                var k = p.stretch * p.size;
                // (So far out that what was touched is on its outside, and then in a little, so that round ones hold on to each other.)
                Vector3 e = Vector3.Scale(room.extents, k), m = Quaternion.Inverse(turn) * n;
                float far = 1f / new Vector3(m.x / e.x, m.y / e.y, m.z / e.z).magnitude;
                return foot + n * (far - Mathf.Min(far * 0.3f, 0.16f)) - turn * Vector3.Scale(room.center, k);
            }
            if (slot == PartSlot.Window || slot == PartSlot.Armour || slot == PartSlot.Charm) return foot;
            var fit = FitOf(d, p);
            if (fit == Fit.Trail) return foot;
            if (fit == Fit.Out) return foot - n * 0.05f;
            if (p.id == "oars" || p.id == "legs") return foot + n * 0.08f;
            var r = RoomOf(s, d, p);
            // (On top of something it stands, even if that is a little slanted.)
            if (n.y > 0.75f) n = Vector3.up;
            float off = Vector3.Scale(Vector3.Scale(Quaternion.Inverse(turn) * n, p.stretch), r.extents).magnitude;
            return foot + n * (off + (n.y > 0.75f ? -0.05f : d.Ship ? 0.14f : 0.04f)) - turn * Vector3.Scale(r.center, p.stretch);
        }

        /// The middle that it is turned round: of blocks and of what stands upright its own, of all else where it touches.
        static Vector3 PivotOf(Shape s, Design d, DesignPart p)
        {
            if (p.Block) return Frame(p).MultiplyPoint3x4(BlockRoom(p.id).center);
            if (Holds(d, p)) return p.foot;
            return Frame(p).MultiplyPoint3x4(RoomOf(s, d, p).center);
        }
        /// Does it hold on right at its foot (and not beside it, with its middle)?
        static bool Holds(Design d, DesignPart p) => !p.Block && (p.Def.slot == PartSlot.Window || p.Def.slot == PartSlot.Armour || p.Def.slot == PartSlot.Charm || FitOf(d, p) != Fit.Upright || p.id == "oars" || p.id == "legs");
        public Vector3 Pivot(DesignPart p) => PivotOf(shape, design, p);

        /// How it stands after foot, n, spin, size or stretch have changed.
        static void Settle(Shape s, Design d, DesignPart p)
        {
            var turn = Stance(d, p, p.n) * Quaternion.Euler(p.spin);
            p.lean = turn.eulerAngles;
            p.at = Beside(s, d, p, turn);
        }

        /// Puts it where something was touched: there, its outside is n. (Nearly in the middle is in the middle.)
        public static void Seat(Design d, DesignPart p, Vector3 touched, Vector3 n)
        {
            p.free = p.placed = true;
            bool over = touched.x < 0f;
            // (One that is on both sides has no side of its own.)
            p.left = over && !p.twin;
            if (over) { touched.x = -touched.x; n.x = -n.x; }
            if (touched.x < 0.08f && Mathf.Abs(n.x) < 0.5f) { touched.x = n.x = 0f; p.left = false; n = n.sqrMagnitude < 1e-4f ? Vector3.up : n.normalized; }
            (p.foot, p.n) = (touched, n);
            var s = new Shape(BodyNow(d));
            Settle(s, d, p);
            if (!p.Block || p.at.x > 0.1f && Mathf.Abs(n.x) > 0.01f) return;
            if (p.at.x < 0.1f) { p.foot.x -= p.at.x; p.at.x = 0f; p.left = false; }
        }
        static int BodyNow(Design d) => Mathf.Clamp(d.body, 0, DesignParts.BodiesOf(d.kind).Length - 1) + d.kind * 20;

        /// Everything that sits on it, and on that.
        public static List<DesignPart> On(Design d, DesignPart p, bool self = false)
        {
            var all = new List<DesignPart> { p };
            for (int i = 0; i < all.Count; i++) foreach (var q in d.parts) if (q.placed && q.on == all[i].key && q.key != q.on && !all.Contains(q)) all.Add(q);
            if (!self) all.RemoveAt(0);
            return all;
        }

        static readonly Matrix4x4 Mirror_ = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));

        /// Does something to one (moves it, turns it, stretches it), and takes along what sits on it.
        public static void Change(Design d, DesignPart p, Action act)
        {
            var was = Frame(p);
            var turned = Quaternion.Euler(p.lean);
            bool left = p.left;
            act();
            Carry(d, p, was, turned, p.left != left);
        }
        static void Carry(Design d, DesignPart p, Matrix4x4 was, Quaternion turned, bool over)
        {
            var s = new Shape(BodyNow(d));
            var by = Frame(p) * was.inverse;
            var turn = Quaternion.Euler(p.lean) * Quaternion.Inverse(turned);
            foreach (var q in d.parts)
            {
                if (!q.placed || q == p || q.on != p.key || q.key == q.on) continue;
                var before = Frame(q);
                var stood = Quaternion.Euler(q.lean);
                var (m, r) = (by, turn);
                // (It sits on the other half of something that is there only once.)
                if (!p.Both && q.left != (over ? !p.left : p.left) && !p.Central) { m = Mirror_ * by * Mirror_; r = Mirrored(turn); }
                if (over) q.left = !q.left;
                var middle = q.Block ? m.MultiplyPoint3x4(q.at) : Vector3.zero;
                q.foot = m.MultiplyPoint3x4(q.foot);
                q.n = m.inverse.transpose.MultiplyVector(q.n).normalized;
                // What rolls stays upright, and a weapon too; anything else turns along.
                bool upright = q.Def.slot == PartSlot.Weapon || q.Def.slot == PartSlot.Moves && FitOf(d, q) == Fit.Upright && d.kind == 0;
                if (!upright) q.spin = (Quaternion.Inverse(Stance(d, q, q.n)) * r * stood).eulerAngles;
                Settle(s, d, q);
                if (q.Block) q.at = middle;
                Carry(d, q, before, stood, over);
            }
        }

        /// Turns it by this much, seen from the vehicle, round its middle.
        public static void Turn(Design d, DesignPart p, Quaternion by) => Change(d, p, () =>
        {
            var s = new Shape(BodyNow(d));
            var mid = PivotOf(s, d, p);
            var turn = by * Quaternion.Euler(p.lean);
            p.spin = (Quaternion.Inverse(Stance(d, p, p.n)) * turn).eulerAngles;
            Settle(s, d, p);
            p.at += mid - PivotOf(s, d, p);
        });
        /// Stretches it and makes it bigger or smaller. (Blocks keep their middle; all else still touches where it did.)
        public static void Resize(Design d, DesignPart p, Vector3 stretch, float size) => Change(d, p, () => Resize_(d, p, stretch, size));
        static void Resize_(Design d, DesignPart p, Vector3 stretch, float size)
        {
            var s = new Shape(BodyNow(d));
            var mid = PivotOf(s, d, p);
            for (int i = 0; i < 3; i++) stretch[i] = Mathf.Clamp(stretch[i], Design.Least, Design.Most);
            // (What rolls stays round.)
            if (Rolls(d, p)) stretch.z = stretch.y;
            (p.stretch, p.size) = (stretch, size);
            Settle(s, d, p);
            if (p.Block) p.at += mid - PivotOf(s, d, p);
        }
        public static bool Rolls(Design d, DesignPart p) => p.Def.slot == PartSlot.Moves && (d.kind == 0 && p.id != "legs" && p.id != "tracks" && p.id != "hover" || p.id == "paddles" || p.id == "sternwheel");

        /// How deep something sits in what it is on. Looked at when it begins to be stretched, so that it can be kept that way.
        public class Grasp
        {
            const int Cells = 40;
            Vector3[] own, under;
            int[] ownTris, underTris;
            Vector3 n, u, v;
            float deep;
            bool holds;
            Design whole;

            /// What is on `on`, as the body shows it now. (Everything is seen as for the right one of two.)
            public static Grasp Of(VehicleBody body, Design d, DesignPart p)
            {
                // (One in the middle stays in the middle: only up and down, forward and back.)
                var n = p.Central ? new Vector3(0f, p.n.y, p.n.z) : p.n;
                var g = new Grasp { n = n.normalized, whole = d };
                // (What lies flat is bent to it anyway.)
                if (!p.placed || p.on == 0 || Lies(p) || n.magnitude < 0.4f) return g;
                g.u = Vector3.Cross(g.n, Mathf.Abs(g.n.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                g.v = Vector3.Cross(g.n, g.u);
                (g.under, g.underTris) = Corners(body, p.Left ? Mirror_ : Matrix4x4.identity, q => q.key == p.on);
                for (int i = 0; i < g.under.Length; i++) g.under[i] = g.Seen(g.under[i]);
                g.Drawn(p);
                g.holds = g.Depth(p, out g.deep);
                return g;
            }

            /// Its own shape, seen from itself. (Drawn all by itself, as if it were the right one.)
            void Drawn(DesignPart p)
            {
                var one = JsonUtility.FromJson<DesignPart>(JsonUtility.ToJson(p));
                (one.twin, one.left, one.on, one.key) = (false, false, 0, 1);
                var alone = new Design { kind = whole.kind, body = whole.body, main = whole.main, second = whole.second };
                alone.parts.Add(one);
                var by = new GameObject("alone").AddComponent<VehicleBody>();
                Bare = true;
                try { by.Build(alone, true); } finally { Bare = false; }
                (own, ownTris) = Corners(by, Frame(p).inverse, _ => true);
                by.gameObject.SetActive(false);
                Cell.CellAssets.Kill(by.gameObject);
            }

            Vector3 Seen(Vector3 q) => new Vector3(Vector3.Dot(q, u), Vector3.Dot(q, v), Vector3.Dot(q, n));

            static (Vector3[], int[]) Corners(VehicleBody body, Matrix4x4 then, Predicate<DesignPart> which)
            {
                var all = new List<Vector3>();
                var tris = new List<int>();
                foreach (var (part, model) in body.models)
                {
                    var f = model.GetComponent<MeshFilter>();
                    if (f == null || f.sharedMesh == null || !which(part)) continue;
                    var to = Matrix4x4.TRS(model.localPosition, model.localRotation, model.localScale);
                    if (model.parent != body.transform) to = Matrix4x4.TRS(model.parent.localPosition, model.parent.localRotation, model.parent.localScale) * to;
                    to = then * Matrix4x4.Translate(Vector3.down * body.shape.ride) * to;
                    int k = all.Count;
                    foreach (var q in f.sharedMesh.vertices) all.Add(to.MultiplyPoint3x4(q));
                    foreach (int t in f.sharedMesh.triangles) tris.Add(t + k);
                }
                return (all.ToArray(), tris.ToArray());
            }

            /// How far its underside is below the outside of what it is on, where that is most. False: it is nowhere over it.
            bool Depth(DesignPart p, out float most)
            {
                most = float.MinValue;
                if (own == null || own.Length == 0 || under.Length == 0) return false;
                var m = Frame(p);
                var at = new Vector3[own.Length];
                Vector2 low = Vector2.one * float.MaxValue, high = -low;
                for (int i = 0; i < own.Length; i++) { at[i] = Seen(m.MultiplyPoint3x4(own[i])); low = Vector2.Min(low, at[i]); high = Vector2.Max(high, at[i]); }
                var step = (high - low) / Cells;
                if (step.x < 1e-5f || step.y < 1e-5f) return false;
                // (Two pictures of heights: its lowest ones, and the highest ones of what it is on.)
                float[] Heights(Vector3[] c, int[] tris, float sign)
                {
                    var far = new float[Cells * Cells];
                    for (int i = 0; i < far.Length; i++) far[i] = float.MinValue;
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        Vector3 a = c[tris[i]], b = c[tris[i + 1]], e = c[tris[i + 2]];
                        int x0 = Mathf.Max(0, Mathf.CeilToInt((Mathf.Min(a.x, Mathf.Min(b.x, e.x)) - low.x) / step.x - 0.5f)), x1 = Mathf.Min(Cells - 1, Mathf.FloorToInt((Mathf.Max(a.x, Mathf.Max(b.x, e.x)) - low.x) / step.x - 0.5f));
                        int y0 = Mathf.Max(0, Mathf.CeilToInt((Mathf.Min(a.y, Mathf.Min(b.y, e.y)) - low.y) / step.y - 0.5f)), y1 = Mathf.Min(Cells - 1, Mathf.FloorToInt((Mathf.Max(a.y, Mathf.Max(b.y, e.y)) - low.y) / step.y - 0.5f));
                        if (x0 > x1 || y0 > y1) continue;
                        float whole = (b.x - a.x) * (e.y - a.y) - (e.x - a.x) * (b.y - a.y);
                        if (Mathf.Abs(whole) < 1e-10f) continue;
                        for (int y = y0; y <= y1; y++)
                            for (int x = x0; x <= x1; x++)
                            {
                                float px = low.x + (x + 0.5f) * step.x - a.x, py = low.y + (y + 0.5f) * step.y - a.y;
                                float s = (px * (e.y - a.y) - (e.x - a.x) * py) / whole, t = ((b.x - a.x) * py - px * (b.y - a.y)) / whole;
                                if (s < 0f || t < 0f || s + t > 1f) continue;
                                float h = sign * (a.z + s * (b.z - a.z) + t * (e.z - a.z));
                                if (h > far[y * Cells + x]) far[y * Cells + x] = h;
                            }
                    }
                    return far;
                }
                float[] mine = Heights(at, ownTris, -1f), its = Heights(under, underTris, 1f);
                for (int i = 0; i < mine.Length; i++) if (mine[i] > float.MinValue && its[i] > float.MinValue) most = Mathf.Max(most, mine[i] + its[i]);
                // (Thin things can lie between the dots: their corners, too.)
                foreach (var q in at)
                {
                    int k = Mathf.Min(Cells - 1, (int)((q.y - low.y) / step.y)) * Cells + Mathf.Min(Cells - 1, (int)((q.x - low.x) / step.x));
                    if (its[k] > float.MinValue) most = Mathf.Max(most, its[k] - q.z);
                }
                return most > float.MinValue;
            }

            /// Stretches it, or makes it bigger or smaller. It sits as deep in what it is on as it did, and never goes further into it.
            public void Resize(Design d, DesignPart p, Vector3 stretch, float size) => Change(d, p, () =>
            {
                VehicleBody.Resize_(d, p, stretch, size);
                if (!holds) return;
                // (Blocks only get longer or shorter. Other things are drawn anew: thick rods stay thick, oars dip as far as before.)
                if (!p.Block) Drawn(p);
                if (!Depth(p, out float now)) return;
                var by = n * (now - deep);
                p.foot += by;
                p.at += by;
            });
        }

        /// How far it reaches from its middle, along each of its own ways.
        public Vector3 HalfOf(DesignPart p)
        {
            if (p.Block) return Vector3.Scale(BlockRoom(p.id).extents, p.stretch) * p.size;
            if (p.Def.slot == PartSlot.Window || p.Def.slot == PartSlot.Armour) return Vector3.Scale(V(0.42f, 0.1f, 0.42f), p.stretch) * p.size;
            return Vector3.Scale(RoomOf(shape, design, p).extents, p.stretch);
        }

        /// The biggest that something made of blocks can be, in its own metres.
        public static Vector3 Limit(int kind) => V(4f, 4f, 7f) * (kind == 3 ? 2f : 1f);

        /// Sits down on the blocks near this place (seen from the vehicle's middle), coming from outside. Gives back whether there was anything.
        public bool Land(Design d, DesignPart p, Vector3 point, Vector3 n, Predicate<DesignPart> only)
        {
            var side = p.left ? V(-1f, 1f, 1f) : Vector3.one;
            (point, n) = (Vector3.Scale(point, side), Vector3.Scale(n, side));
            var mid = RoomOfBlocks(d).center;
            foreach (var to in new[] { -n, (mid - point).normalized, Vector3.down })
            {
                if (to.sqrMagnitude < 0.5f || !Touch(new Ray(point - to * 9f, to), null, out var at, out var way, out var what, only)) continue;
                Seat(d, p, at, way);
                p.on = what.key;
                return true;
            }
            return false;
        }

        // ---------- Out of an older design ----------

        /// The same made of blocks: its hull is one, and every piece of every set is put where it was.
        public static Design Blocky(Design d)
        {
            if (d.Built) return d.Clone();
            var made = d.Clone();
            made.parts.Clear();
            var s = new Shape(d);
            made.parts.Add(new DesignPart { id = d.Body.id, free = true, placed = true, twin = true, key = 1, on = 0 });
            foreach (var p in d.parts)
            {
                if (p.Def == null) continue;
                foreach (var q in p.free ? new List<DesignPart> { p } : Unfold(d, p))
                {
                    var (at, n) = Spot(s, q);
                    at.y -= s.ride;
                    bool left = q.Left, central = q.Central;
                    var c = new DesignPart { id = q.id, size = q.size, twin = q.twin, key = made.NextKey, on = 1, free = true, placed = true };
                    if (central) at.x = n.x = 0f;
                    (c.foot, c.n, c.left) = (at, n.sqrMagnitude < 1e-4f ? Vector3.up : n.normalized, left);
                    Settle(s, made, c);
                    made.parts.Add(c);
                }
            }
            return made;
        }

        // ---------- Following the surface ----------

        /// Flat things that lie on it are bent to it: how high it is round their middle, in a net of so many points each way.
        public const int Net = 7;
        public static bool Lies(DesignPart p) => p.placed && (p.Def.slot == PartSlot.Armour || p.id == "win-long");
        /// How far from its middle the net reaches.
        public static float NetReach(DesignPart p) => 0.95f * Mathf.Max(0.5f, p.size) * Mathf.Max(p.stretch.x, p.stretch.z);
        static Func<Vector3, Vector3> Bent(DesignPart p)
        {
            if (p.drape == null || p.drape.Length != Net * Net) return q => q;
            float reach = NetReach(p);
            return q =>
            {
                float x = Mathf.Clamp((q.x / reach + 1f) * 0.5f * (Net - 1), 0f, Net - 1.001f), z = Mathf.Clamp((q.z / reach + 1f) * 0.5f * (Net - 1), 0f, Net - 1.001f);
                int i = (int)x, k = (int)z;
                float High(int a, int b) => p.drape[b * Net + a];
                q.y += Mathf.Lerp(Mathf.Lerp(High(i, k), High(i + 1, k), x - i), Mathf.Lerp(High(i, k + 1), High(i + 1, k + 1), x - i), z - k);
                return q;
            };
        }

        // ---------- Touching it (in the maker) ----------

        readonly Dictionary<Mesh, (Vector3[] at, Vector3[] n, int[] tris)> felt = new Dictionary<Mesh, (Vector3[], Vector3[], int[])>();
        /// What a ray meets first, seen from the vehicle's middle: where, which way is out there, and what it is. not: these are left out.
        public bool Touch(Ray ray, ICollection<DesignPart> not, out Vector3 at, out Vector3 n, out DesignPart what, Predicate<DesignPart> only = null) => Touch(ray, not, out at, out n, out what, only, models);
        bool Touch(Ray ray, ICollection<DesignPart> not, out Vector3 at, out Vector3 n, out DesignPart what, Predicate<DesignPart> only, IEnumerable<(DesignPart, Transform)> all)
        {
            touched = (null, 0);
            (at, n, what) = (default, Vector3.up, null);
            float least = float.MaxValue;
            var up = Vector3.up * shape.ride;
            var (from, way) = (ray.origin + up, ray.direction);
            foreach (var (part, model) in all)
            {
                if (not != null && not.Contains(part) || only != null && !only(part)) continue;
                var to = Matrix4x4.TRS(model.localPosition, model.localRotation, model.localScale);
                if (model.parent != transform) to = Matrix4x4.TRS(model.parent.localPosition, model.parent.localRotation, model.parent.localScale) * to;
                var back = to.inverse;
                var f = model.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null) continue;
                var (o, d) = (back.MultiplyPoint3x4(from), back.MultiplyVector(way));
                float t = Meet(f.sharedMesh, o, d, out var hit);
                if (t >= least) continue;
                least = t;
                touched = (f.sharedMesh, met);
                at = to.MultiplyPoint3x4(o + d * t) - up;
                n = back.transpose.MultiplyVector(hit).normalized;
                what = part;
            }
            if (what != null && Vector3.Dot(n, way) > 0f) n = -n;
            return what != null;
        }
        float Meet(Mesh mesh, Vector3 o, Vector3 d, out Vector3 n)
        {
            n = Vector3.up;
            float least = float.MaxValue;
            if (!mesh.bounds.IntersectRay(new Ray(o, d))) return least;
            if (!felt.TryGetValue(mesh, out var s)) felt[mesh] = s = (mesh.vertices, mesh.normals, mesh.triangles);
            for (int i = 0; i < s.tris.Length; i += 3)
            {
                Vector3 a = s.at[s.tris[i]], b = s.at[s.tris[i + 1]], c = s.at[s.tris[i + 2]];
                float ex = b.x - a.x, ey = b.y - a.y, ez = b.z - a.z, fx = c.x - a.x, fy = c.y - a.y, fz = c.z - a.z;
                float hx = d.y * fz - d.z * fy, hy = d.z * fx - d.x * fz, hz = d.x * fy - d.y * fx, det = ex * hx + ey * hy + ez * hz;
                if (det < 1e-10f && det > -1e-10f) continue;
                float qx = o.x - a.x, qy = o.y - a.y, qz = o.z - a.z, u = (qx * hx + qy * hy + qz * hz) / det;
                if (u < 0f || u > 1f) continue;
                float cx = qy * ez - qz * ey, cy = qz * ex - qx * ez, cz = qx * ey - qy * ex, v = (d.x * cx + d.y * cy + d.z * cz) / det;
                if (v < 0f || u + v > 1f) continue;
                float t = (fx * cx + fy * cy + fz * cz) / det;
                if (t <= 0f || t >= least) continue;
                least = t;
                met = s.tris[i];
                n = s.n[s.tris[i]] * (1f - u - v) + s.n[s.tris[i + 1]] * u + s.n[s.tris[i + 2]] * v;
                // (Where a corner has no way out of its own.)
                if (n.sqrMagnitude < 0.01f) n = Vector3.Cross(b - a, c - a);
            }
            return least;
        }

        // ---------- Its panels (for the brush) ----------

        /// The mesh that was touched last, and a corner of the triangle.
        (Mesh mesh, int vert) touched;
        int met;
        readonly Dictionary<Mesh, (int vert, int number, int side)[]> panels = new Dictionary<Mesh, (int, int, int)[]>();
        readonly List<(DesignPart part, Transform model)> blades_ = new List<(DesignPart, Transform)>();
        IEnumerable<(DesignPart part, Transform model)> Models { get { foreach (var m in models) yield return m; foreach (var m in blades_) yield return m; } }

        /// Which panel of which part a ray meets first: its number, and on which side of a pair it is (0: there is no pair).
        public bool PanelAt(Ray ray, out DesignPart part, out int number, out int side, out Vector3 at)
        {
            (number, side) = (-1, 0);
            if (!Touch(ray, null, out at, out _, out part, null, Models) || !panels.TryGetValue(touched.mesh, out var all)) return false;
            foreach (var p in all) if (p.vert <= touched.vert) (number, side) = (p.number, p.side); else break;
            return number >= 0;
        }

        /// Every panel there is, of what is in the maker.
        public IEnumerable<(DesignPart part, int number, int side)> Panels { get { foreach (var (part, model) in Models) if (model.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null && panels.TryGetValue(f.sharedMesh, out var all)) foreach (var p in all) yield return (part, p.number, p.side); } }

        /// The colour a panel has now.
        public Color ColorOf(DesignPart part, int number)
        {
            foreach (var (p, model) in Models)
                if (p == part && model.TryGetComponent<MeshFilter>(out var f) && panels.TryGetValue(f.sharedMesh, out var all))
                    foreach (var x in all) if (x.number == number) return f.sharedMesh.colors[x.vert];
            return Color.clear;
        }

        readonly List<(Mesh mesh, Color[] was)> previews = new List<(Mesh, Color[])>();
        /// Shows how panels would look in this colour, until Unpreview.
        public void Preview(IEnumerable<(DesignPart part, int number, int side)> which, Color color, float much)
        {
            Unpreview();
            color = Works.Seen(color);
            var seen = new Dictionary<Mesh, Color[]>();
            foreach (var (part, number, side) in which)
                foreach (var (p, model) in Models)
                {
                    var mesh = p == part ? model.GetComponent<MeshFilter>()?.sharedMesh : null;
                    if (mesh == null || !panels.TryGetValue(mesh, out var all)) continue;
                    for (int i = 0; i < all.Length; i++)
                    {
                        if (all[i].number != number || side != 0 && all[i].side != side) continue;
                        if (!seen.TryGetValue(mesh, out var now)) { seen[mesh] = now = mesh.colors; previews.Add((mesh, mesh.colors)); }
                        for (int k = all[i].vert, to = i + 1 < all.Length ? all[i + 1].vert : now.Length; k < to; k++) { float a = now[k].a; now[k] = Color.Lerp(now[k], color, much); now[k].a = a; }
                    }
                }
            foreach (var (mesh, now) in seen) mesh.colors = now;
        }
        public void Unpreview()
        {
            foreach (var (mesh, was) in previews) if (mesh != null) mesh.colors = was;
            previews.Clear();
        }

        /// Looks how the surface is round one that lies on it. Gives back whether that is another way than before.
        public bool Drape(DesignPart p)
        {
            if (!Lies(p)) return false;
            float reach = NetReach(p);
            var turn = Quaternion.Euler(p.lean);
            var net = new float[Net * Net];
            // (A flat piece never bends more than halfway round.)
            for (int k = 0; k < Net; k++)
                for (int i = 0; i < Net; i++)
                {
                    // (Beyond an edge it goes down only so steeply.)
                    float aside = new Vector2(i * 2f / (Net - 1) - 1f, k * 2f / (Net - 1) - 1f).magnitude * reach, least = -0.6f * aside;
                    var q = p.foot + turn * new Vector3((i * 2f / (Net - 1) - 1f) * reach, 0f, (k * 2f / (Net - 1) - 1f) * reach);
                    if (p.left && !p.Both) q.x = -q.x;
                    var n = p.left && !p.Both ? new Vector3(-p.n.x, p.n.y, p.n.z) : p.n;
                    net[k * Net + i] = Touch(new Ray(q + n * 0.5f * reach, -n), null, out var at, out _, out _, x => x.Block) ? Mathf.Clamp(0.5f * reach - (q + n * 0.5f * reach - at).magnitude, least, 0.6f * aside) : least;
                }
            bool same = p.drape != null && p.drape.Length == net.Length;
            for (int i = 0; same && i < net.Length; i++) same = Mathf.Abs(net[i] - p.drape[i]) < 0.004f;
            p.drape = net;
            return !same;
        }
    }
}

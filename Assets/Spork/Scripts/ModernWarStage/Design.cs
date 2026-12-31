using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// A part of a design: which, how far forward it sits (0 back, 1 front), how far round the body (windows and extras: 0 on top, 90 at both sides), and how big it is.
    [Serializable]
    public class DesignPart
    {
        public string id;
        public float along = 0.5f, turn, size = 1f;
        /// Was it put there by hand? Then it is one piece (a wheel, a wing) and can be anywhere: on the hull (face 0), or on its flat back (1)
        /// or front (2); there along is how far from the middle it is, and turn which way. twin: the same on the other side. (Otherwise it is a
        /// whole set in its usual places.)
        public bool free, twin;
        public int face;
        public DesignPartDef Def => DesignParts.Of(id);

        /// Is it a block, or does it sit on one? Then it is always free, too, and keeps its own place: where its middle is, seen from the middle of
        /// the vehicle; how it stands; and how much it is stretched. All of that is for the right side. left: it is only at the left.
        public bool placed, left;
        public Vector3 at, lean, stretch = Vector3.one;
        /// Where it touches what it sits on, which way is out there, and how it was turned by hand (see VehicleBody.Settle).
        public Vector3 foot, n = Vector3.up, spin;
        /// Its number, and the number of what it sits on (0: nothing).
        public int key, on;
        /// How the surface below it is bent, if it lies on it (see VehicleBody.Bent).
        public float[] drape;
        public bool Block => placed && Def?.slot == PartSlot.Body;

        /// Its panels that were filled with the brush (see VehicleBody.Dabs for their numbers). side: 0 on both of a pair, 1 only right, -1 only left.
        [Serializable]
        public class Dab { public int panel, side; public Color color; }
        public List<Dab> dabs = new List<Dab>();
        /// The colour a panel was filled with, if it was.
        public Color? Filled(int panel, int side)
        {
            if (dabs == null) return null;
            if (side == 0) side = left ? -1 : 1;
            foreach (var d in dabs) if (d.panel == panel && (d.side == 0 || d.side == side)) return d.color;
            return null;
        }
        /// Fills a panel; without a colour it is as it was at first.
        public void Fill(int panel, int side, Color? color)
        {
            dabs ??= new List<Dab>();
            dabs.RemoveAll(d => d.panel == panel && (side == 0 || d.side == side));
            // (What was on both is only on the other one now.)
            if (side != 0) foreach (var d in dabs) if (d.panel == panel && d.side == 0) d.side = -side;
            if (color is Color c) dabs.Add(new Dab { panel = panel, side = side, color = c });
        }
        /// It was one of a pair and is alone now: it keeps what its side had.
        public void Alone(bool isLeft)
        {
            if (dabs == null) return;
            dabs.RemoveAll(d => d.side == (isLeft ? 1 : -1));
            foreach (var d in dabs) d.side = 0;
        }

        /// How far forward on the hull a free one is.
        public float T => Mathf.Lerp(Rear, 1f - Rear, along);
        /// (Nearly at its very ends: round hulls have a back, too.)
        public const float Rear = 0.004f;
        /// In the middle there is only one of it, mirror or not.
        public bool Central => placed ? Mathf.Abs(Block ? at.x : foot.x) < 0.04f : face == 0 ? Mathf.Abs(turn) < 5f || Mathf.Abs(turn) > 175f : along * Mathf.Abs(Mathf.Sin(turn * Mathf.Deg2Rad)) < 0.06f;
        public bool Both => twin && !Central;
        public bool Left => !Both && (placed ? left && !Central : !Central && turn < 0f);
        public IEnumerable<float> Sides { get { if (!Left) yield return 1f; if (Left || Both) yield return -1f; } }
    }

    /// What a vehicle can do.
    public struct DesignNumbers
    {
        /// Metres a second, how much it takes, how far it reaches, how well it climbs (aircraft: how quickly they turn; 0..1), and what it costs.
        public float speed, strength, reach, climb;
        public int price;
        /// How much there is to build: a yard needs longer for more.
        public float work;
        public Arm arm;
        /// What a shot breaks, and the seconds between two.
        public float hit, every;
        public bool quills, boat, air, ship;
        /// How many land vehicles have room on it.
        public int carries;
        public bool Kind => arm == Arm.Horn || arm == Arm.Gifts;
        /// What it breaks in a second.
        public float Damage => Kind || every <= 0f ? 0f : hit / every;

        static readonly string[] LandBars = { "Speed", "Strength", "Damage", "Reach", "Climbing", "Build time" }, BoatBars = { "Speed", "Strength", "Damage", "Reach", "Carries", "Build time" }, AirBars = { "Speed", "Strength", "Damage", "Reach", "Turning", "Build time" };
        static readonly string[] ShipBars = { "Speed", "Strength", "Distance", "Steering", "Room", "" };
        public static string[] BarNames(int kind) => kind == 1 ? BoatBars : kind == 2 ? AirBars : kind == 3 ? ShipBars : LandBars;
        public float Bar(int i) => Mathf.Clamp01(ship ? i switch
        {
            0 => speed / 12.5f, 1 => strength / 115f, 2 => reach / 13.5f, 3 => climb, 4 => carries / 10f, _ => 0f
        } : air ? i switch
        {
            0 => (speed - 6f) / 21f, 1 => strength / 270f, 2 => Damage / 16f, 3 => reach / 26f, 4 => climb, _ => work / 125f
        } : boat ? i switch
        {
            0 => (speed - 4f) / 13f, 1 => strength / 520f, 2 => Damage / 32f, 3 => reach / 50f, 4 => carries / 3f, _ => work / 130f
        } : i switch
        {
            0 => (speed - 1.5f) / 11.5f, 1 => strength / 270f, 2 => Damage / 22f, 3 => reach / 34f, 4 => climb, _ => work / 95f
        });
        /// 0 gentle slopes, 1 hills, 2 nearly everything (see SeaWays).
        public int Grade => climb < 0.36f ? 0 : climb < 0.62f ? 1 : 2;
    }

    /// Something you designed: a land vehicle, a boat, an aircraft or the great ship. (Its size next to others is always the same, whatever is on it.)
    [Serializable]
    public class Design : ISerializationCallbackReceiver
    {
        /// Big eyes could be put on designs once. There are none any more: what still has them loses them as it is read.
        /// And the great ship could have two bells for an engine: who had them has rockets now.
        static readonly string[] Gone = { "eyes", "boat-eyes", "air-eyes", "ship-eyes" };
        public const string Bells = "ship-bells", InsteadOfBells = "ship-rockets";
        public void OnBeforeSerialize() { }
        public void OnAfterDeserialize()
        {
            if (parts == null) return;
            parts.RemoveAll(p => p != null && Array.IndexOf(Gone, p.id) >= 0);
            foreach (var p in parts) if (p != null && p.id == Bells) p.id = InsteadOfBells;
        }

        public string name = "";
        /// 0 a land vehicle, 1 a boat, 2 an aircraft, 3 the great ship; and which of the bodies there are for it.
        public int kind, body;
        public bool Boat => kind == 1;
        public bool Air => kind == 2;
        public bool Ship => kind == 3;
        /// Does a balloon hold it up?
        public bool Hangs => Air && (Built ? parts.Exists(p => p.Block && p.Def.balloon) : Body.balloon);
        /// Is it put together out of blocks? (Then body is only the one that it began with.)
        public bool Built { get { foreach (var p in parts) if (p.placed) return true; return false; } }
        public const int MostBlocks = 16, MostParts = 40;
        public int Blocks => parts.Count(p => p.Block);
        public int NextKey { get { int most = 0; foreach (var p in parts) most = Mathf.Max(most, p.key); return most + 1; } }
        /// Is there room for one more, and for so many?
        public bool Room(bool block, int more = 1) => block ? Blocks + more <= MostBlocks : parts.Count - Blocks + more <= MostParts;
        public List<DesignPart> parts = new List<DesignPart>();
        public Color main = new Color(0.2f, 0.7f, 0.7f), second = Wood;

        public static readonly Color Wood = new Color(0.52f, 0.34f, 0.21f);
        public const int Book = 6;
        /// Every vehicle costs the same, whatever is on it, and so does every boat and every aircraft. (The great ship costs nothing.)
        public static int PriceOf(int kind) => kind == 0 ? 2000 : kind == 1 ? 2500 : kind == 2 ? 5000 : 0;
        public const float Small = 0.75f, Big = 1.35f;
        /// Blocks can be smaller and bigger than parts, and everything can be stretched this much each way.
        public const float SmallBlock = 0.35f, BigBlock = 1.8f, Least = 0.4f, Most = 2.5f;

        public Design Clone() => JsonUtility.FromJson<Design>(JsonUtility.ToJson(this));
        public DesignPart In(PartSlot s) => parts.Find(p => p.Def?.slot == s);
        public DesignPartDef Body { get { var all = DesignParts.BodiesOf(kind); return all[Mathf.Clamp(body, 0, all.Length - 1)]; } }

        /// What a page of the book begins with: the plain body, with nothing on it. (The great ship is there from the start.)
        public static Design Plain(int kind, Color colour) => kind == 3 ? ShipStarter(colour) : new Design { kind = kind, name = kind == 1 ? "Waddler" : kind == 2 ? "Buzzer" : "Trundler", main = colour };

        /// A good one to begin with, ready to drive.
        public static Design First(Color colour)
        {
            var d = new Design { name = "Trundler", main = colour };
            d.Put("bigwheels"); d.Put("thrower", 0.62f); d.Put("kettle", 0.17f); d.Put("planks");
            return d;
        }

        /// Finished ones (they were in the book from the beginning before it began with a plain one): one that throws, a quick one, and one that breaks nothing.
        public static Design[] Starters(Color colour)
        {
            var quick = new Design { name = "Skitter", main = Color.Lerp(colour, new Color(1f, 0.93f, 0.75f), 0.35f) };
            quick.Put("wheels"); quick.Put("rattler", 0.6f); quick.Put("tread", 0.17f); quick.Put("pennant", 0.32f, 0f);
            var kind = new Design { name = "Tootler", main = colour, second = new Color(0.72f, 0.53f, 0.34f), body = 1 };
            kind.Put("bigwheels"); kind.Put("horn", 0.62f); kind.Put("kettle", 0.15f); kind.Put("scales"); kind.Put("lantern", 0.9f, 50f);
            return new[] { First(colour), quick, kind };
        }

        /// The same of boats: one that carries your vehicles over the sea, a quick one that throws, and one that breaks nothing.
        public static Design[] BoatStarters(Color colour)
        {
            var ferry = new Design { kind = 1, name = "Waddler", main = colour };
            ferry.Put("paddles"); ferry.Put("ferry"); ferry.Put("boat-rattler", 0.92f); ferry.Put("boat-planks");
            var quick = new Design { kind = 1, name = "Splasher", main = Color.Lerp(colour, new Color(1f, 0.93f, 0.75f), 0.35f), body = 1 };
            quick.Put("sails"); quick.Put("boat-thrower", 0.84f); quick.Put("boat-pennant", 0.04f, 0f); quick.Put("boat-scales");
            var kindly = new Design { kind = 1, name = "Hooter", main = colour, second = new Color(0.72f, 0.53f, 0.34f) };
            kindly.Put("oars"); kindly.Put("boat-horn", 0.88f); kindly.Put("cabin"); kindly.Put("boat-lantern", 0.05f, 0f); kindly.Put("boat-shell", 0.95f, 50f);
            return new[] { ferry, quick, kindly };
        }

        /// The same of aircraft: one with a rattler, a slow one that drops stones, and one that only makes music.
        public static Design[] AirStarters(Color colour)
        {
            var first = new Design { kind = 2, name = "Buzzer", main = colour };
            first.Put("broadwings"); first.Put("puller"); first.Put("fishtail"); first.Put("air-rattler");
            var slow = new Design { kind = 2, name = "Drifter", main = Color.Lerp(colour, new Color(1f, 0.93f, 0.75f), 0.3f), body = 1 };
            slow.Put("pushers"); slow.Put("kitetail"); slow.Put("air-thrower", 0.86f); slow.Put("air-lantern", 0.06f, 0f);
            var kindly = new Design { kind = 2, name = "Warbler", main = colour, second = new Color(0.72f, 0.53f, 0.34f) };
            kindly.Put("twowings"); kindly.Put("puller"); kindly.Put("kitetail"); kindly.Put("air-horn"); kindly.Put("air-shell", 0.62f, 70f);
            return new[] { first, slow, kindly };
        }
        /// The great ship as it is until you change it.
        public static Design ShipStarter(Color colour)
        {
            var d = new Design { kind = 3, name = "Far Wanderer", main = colour };
            d.Put("ship-fans"); d.Put("ship-kettles"); d.Put("ship-lookout");
            return d;
        }
        /// The same for a kind.
        public static Design[] StartersOf(int kind, Color colour) => kind == 3 ? new[] { ShipStarter(colour) } : kind == 1 ? BoatStarters(colour) : kind == 2 ? AirStarters(colour) : Starters(colour);

        /// Puts a part on, in the place of what was there. (A body is changed; of windows and extras there can be several. Not told where, they find a free place.)
        public DesignPart Put(string id, float along = -1f, float turn = 30f)
        {
            var def = DesignParts.Of(id);
            if (def == null) return null;
            if (def.slot == PartSlot.Body) { body = Array.IndexOf(DesignParts.BodiesOf(kind), def); return null; }
            bool asked = along >= 0f, several = DesignParts.Several(def.slot);
            if (!asked && kind == 1) along = def.slot == PartSlot.Weapon ? 0.9f : def.slot == PartSlot.Charm ? 0.88f : 0.5f;
            if (!asked && kind == 2) along = def.slot == PartSlot.Weapon ? 0.8f : def.slot == PartSlot.Charm ? 0.84f : 0.5f;
            if (!asked && kind == 3) along = def.slot == PartSlot.Charm ? 0.88f : 0.5f;
            // (When there are too many the oldest makes room.)
            if (several) while (parts.Count(q => q.Def?.slot == def.slot) >= DesignParts.MostOf(def.slot)) parts.Remove(In(def.slot));
            if (!asked && several) (along, turn) = Free(def, turn);
            if (along < 0f) along = def.slot == PartSlot.Engine ? 0.17f : def.slot == PartSlot.Charm ? 0.8f : 0.6f;
            var p = new DesignPart { id = id, along = Mathf.Clamp01(along), turn = several ? turn : 0f };
            if (!several)
            {
                var was = In(def.slot);
                if (was != null) { if (DesignParts.Slides(def.slot) && !asked) p.along = was.along; p.size = was.size; parts.Remove(was); }
            }
            parts.Add(p);
            return p;
        }

        /// One more of what there can be several of, beside those that are there; anything else as Put does. (That is what a click does.)
        public DesignPart Join(string id)
        {
            var def = DesignParts.Of(id);
            if (def == null || DesignParts.Several(def.slot) || !DesignParts.Joins(kind, def.slot)) return Put(id);
            var there = parts.FindAll(p => p.Def?.slot == def.slot);
            if (def.slot == PartSlot.Engine)
            {
                // (A row of them on its back, from behind.)
                float at = 0.17f;
                foreach (float a in new[] { 0.17f, 0.38f, 0.59f, 0.8f, 0.05f, 0.95f, 0.28f, 0.48f, 0.7f }) if (!there.Exists(p => p.face == 0 && Mathf.Abs(p.along - a) < 0.1f)) { at = a; break; }
                return Fit(new DesignPart { id = id, along = at });
            }
            if (!there.Exists(p => p.id == id && !p.free)) return Fit(new DesignPart { id = id });
            var next = VehicleBody.Unfold(this, new DesignPart { id = id })[0];
            var (was, face) = (next.along, next.face);
            foreach (float turn in new[] { next.turn, 40f, 125f })
                foreach (float a in new[] { 0.5f, 0.32f, 0.68f, 0.86f, 0.14f })
                    if (Mathf.Abs(a - was) > 0.08f && !there.Exists(p => p.free && Mathf.Abs(p.along - a) < 0.1f && Mathf.Abs(Mathf.Abs(p.turn) - turn) < 25f)) { (next.along, next.turn, next.face) = (a, face != 0 && turn == next.turn ? 84f : turn, 0); return Fit(next); }
            return Fit(next);
        }

        /// Puts exactly this on; when there are too many of its kind the oldest makes room.
        public DesignPart Fit(DesignPart p)
        {
            var slot = p.Def.slot;
            while (parts.Count(q => q.Def?.slot == slot) >= DesignParts.MostOf(slot)) parts.Remove(In(slot));
            parts.Add(p);
            return p;
        }

        /// The part of land vehicles' decks: which of a boat's carries most.
        public DesignPart Carrier { get { DesignPart best = null; foreach (var p in parts) if (p.Def?.slot == PartSlot.Deck && p.Def.carries > (best?.Def.carries ?? 0)) best = p; return best; } }

        static readonly float[] WindowsAt = { 0.5f, 0.3f, 0.7f, 0.1f, 0.9f }, ExtrasAt = { 0.84f, 0.66f, 0.48f, 0.3f, 0.12f, 0.75f, 0.57f, 0.39f };
        /// Where a window or an extra goes that was only clicked: beside those that are there.
        (float, float) Free(DesignPartDef def, float turn)
        {
            bool window = def.slot == PartSlot.Window, over = def.id == "win-shield";
            if (window) turn = over ? 0f : kind == 0 ? 78f : kind == 1 ? 74f : 80f;
            // (Windows: a row along the side, then one below it, and one above.)
            foreach (float row in window && !over ? new[] { 0f, 28f, -28f } : new[] { 0f })
                foreach (float at in over ? new[] { Air ? 0.52f : Boat ? 0.7f : 0.76f, 0.4f, 0.2f } : window ? WindowsAt : ExtrasAt)
                    if (!parts.Exists(p => p.Def?.slot == def.slot && Mathf.Abs(p.along - at) < 0.08f && Mathf.Abs(p.turn - turn - row) < 25f)) return (at, turn + row);
            return (0.5f, turn);
        }

        /// What it needs before it can be built; null: nothing.
        public string Missing() => Built && Blocks == 0 ? "a block to begin with" : kind >= 2 ? Lacks() : kind == 1 ? In(PartSlot.Moves) == null ? "something that moves it" : In(PartSlot.Weapon) == null && Numbers().carries == 0 ? "a weapon or a deck" : null : In(PartSlot.Moves) == null ? In(PartSlot.Weapon) == null ? "wheels and a weapon" : "wheels" : In(PartSlot.Weapon) == null ? "a weapon" : null;

        string Lacks()
        {
            var all = new List<string>();
            if (Ship)
            {
                // (Sails and a tower are nice to have; it flies without them.)
                return In(PartSlot.Moves) == null ? "an engine" : null;
            }
            if (!Hangs && In(PartSlot.Wings) == null) all.Add("wings");
            if (In(PartSlot.Moves) == null) all.Add("an engine");
            if (In(PartSlot.Weapon) == null) all.Add("a weapon");
            return Listed(all);
        }
        static string Listed(List<string> all) => all.Count == 0 ? null : all.Count == 1 ? all[0] : string.Join(", ", all.Take(all.Count - 1)) + " and " + all[all.Count - 1];

        static readonly DesignPartDef[] middling = new DesignPartDef[DesignParts.Kinds];
        /// What blocks are like that are no hulls: the middle of all hulls of a kind.
        static (DesignPartDef def, float room) Middling(int kind)
        {
            var all = DesignParts.BodiesOf(kind);
            var m = middling[kind] ??= new DesignPartDef { speed = all.Average(b => b.speed), strength = all.Average(b => b.strength), reach = all.Average(b => b.reach), climb = all.Average(b => b.climb), work = all.Average(b => b.work), carries = Mathf.RoundToInt((float)all.Average(b => b.carries)) };
            return (m, all.Average(b => VehicleBody.Volume(b.id)));
        }
        /// What all the blocks are like together: as the hulls they are, each as much as there is of it. More of it is stronger and slower, but never
        /// beyond the strongest and the quickest hull there is.
        DesignPartDef Together()
        {
            if (!Built) return Body;
            var all = DesignParts.BodiesOf(kind);
            var m = Middling(kind);
            float whole = 0f, usual = 0f, speed = 0f, strength = 0f, reach = 0f, climb = 0f, work = 0f, carries = 0f;
            foreach (var p in parts)
            {
                if (!p.Block) continue;
                var (d, room) = p.Def.block ? m : (p.Def, VehicleBody.Volume(p.id));
                float v = VehicleBody.Volume(p.id) * p.size * p.size * p.size * p.stretch.x * p.stretch.y * p.stretch.z * (p.Both ? 2f : 1f);
                whole += v; usual += v * room;
                speed += v * d.speed; strength += v * d.strength; reach += v * d.reach; climb += v * d.climb; work += v * d.work; carries += v * d.carries;
            }
            if (whole <= 0f) return all[0];
            float k = Mathf.Clamp(whole * whole / usual, 0.3f, 2.5f);
            float Within(float sum, float power, Func<DesignPartDef, float> of) { float x = sum / whole; return Mathf.Clamp(x >= 0f ? x * Mathf.Pow(k, power) : x, all.Min(of), all.Max(of)); }
            return new DesignPartDef
            {
                speed = Within(speed, -0.22f, b => b.speed), strength = Within(strength, 0.6f, b => b.strength), reach = Within(reach, 0.1f, b => b.reach), climb = Within(climb, -0.12f, b => b.climb),
                work = Within(work, 0.4f, b => b.work), carries = Mathf.RoundToInt(Within(carries, 0.3f, b => b.carries))
            };
        }

        public DesignNumbers Numbers()
        {
            var b = Together();
            var n = new DesignNumbers { speed = b.speed, strength = b.strength, climb = b.climb, every = 1f, boat = kind == 1, air = kind == 2, ship = Ship, carries = b.carries };
            float more = 0f;
            n.work = b.work;
            n.price = PriceOf(kind);
            // Single pieces count as their part of a set; what is more than a whole set brings a third of it.
            float Share(DesignPart p) => !p.free || DesignParts.Several(p.Def.slot) || p.Def.slot == PartSlot.Weapon ? 1f : (p.Both ? 2f : 1f) / DesignParts.Pieces(p.Def);
            int charms = 0, windows = 0;
            foreach (var p in parts)
            {
                var d = p.Def;
                if (d == null || d.slot == PartSlot.Body) continue;
                // (Of windows and extras only so many count, however many there are.)
                if (d.slot == PartSlot.Charm && ++charms > DesignParts.MostCharms || d.slot == PartSlot.Window && ++windows > DesignParts.MostWindows) continue;
                float all = DesignParts.Several(d.slot) ? 1f : parts.Where(q => q.id == p.id).Sum(Share), part = Share(p) * (all > 1f ? (1f + (all - 1f) / 3f) / all : 1f);
                // (A bigger one does more, weighs more and takes longer to build.)
                float s = p.size;
                n.speed += (d.speed * s - (s - 1f) * 0.6f) * part;
                n.strength += d.strength * s * part;
                n.climb += d.climb * s * part;
                n.work += d.work * s * part;
                s *= part;
                if (d.arm != Arm.None) { s = p.size; n.arm = d.arm; n.hit = d.hit * s; n.every = d.every * Mathf.Lerp(1f, s, 0.45f); n.reach = d.arm == Arm.Ram ? d.reach : d.reach * Mathf.Lerp(1f, s, 0.35f); }
                else more += d.reach * s;
                n.quills |= d.Model == "quills";
                if (!Boat) n.carries += d.carries;
            }
            if (Boat) n.carries += Carrier?.Def.carries ?? 0;
            if (Ship) (n.reach, n.speed) = (Mathf.Max(1f, b.reach + more), Mathf.Clamp(n.speed, 1f, 12.5f));
            // (Without a weapon there is nothing that could reach further; a ram has to touch.)
            if (n.arm != Arm.None && n.arm != Arm.Ram) n.reach += more;
            if (!Ship) n.speed = kind == 2 ? Mathf.Clamp(n.speed, 7f, 27f) : kind == 1 ? Mathf.Clamp(n.speed, 5f, 17f) : Mathf.Clamp(n.speed, 2.4f, 13f);
            n.strength = Mathf.Max(Ship ? 10f : 30f, n.strength);
            n.climb = Mathf.Clamp(n.climb, 0.05f, 1f);
            return n;
        }

        /// Mostly a row of windows, all of one kind.
        void Glaze(System.Random dice, Func<DesignPartDef, bool> have)
        {
            var can = DesignParts.AllOf(kind).Where(p => p.slot == PartSlot.Window && p.id != "win-shield" && have(p)).ToList();
            if (can.Count == 0 || dice.Next(4) == 0) return;
            string id = can[dice.Next(can.Count)].id;
            for (int i = dice.Next(3) + 1; i >= 0; i--) Put(id);
        }

        /// One of any parts there are.
        public static Design Surprise(System.Random dice, Func<DesignPartDef, bool> have, Color colour, bool fierce = false)
        {
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            DesignPartDef Any(PartSlot s)
            {
                var can = DesignParts.All.Where(p => p.slot == s && have(p) && (!fierce || s != PartSlot.Weapon || p.arm != Arm.Horn && p.arm != Arm.Gifts && p.arm != Arm.Smoke)).ToList();
                return can[dice.Next(can.Count)];
            }
            var d = new Design { main = colour, body = Array.IndexOf(DesignParts.Bodies, Any(PartSlot.Body)) };
            d.Put(Any(PartSlot.Moves).id).size = R(0.85f, 1.2f);
            d.Put(Any(PartSlot.Weapon).id, R(0.5f, 0.72f)).size = R(0.85f, 1.2f);
            if (dice.Next(5) > 0) d.Put(Any(PartSlot.Armour).id).size = R(0.85f, 1.2f);
            if (dice.Next(5) > 0) d.Put(Any(PartSlot.Engine).id, R(0.12f, 0.24f)).size = R(0.85f, 1.2f);
            for (int i = dice.Next(4); i > 0; i--) d.Put(Any(PartSlot.Charm).id, R(0.1f, 0.95f), R(0f, 1f) < 0.3f ? 0f : R(20f, 80f)).size = R(0.8f, 1.3f);
            d.Glaze(dice, have);
            d.name = Name(dice);
            return d;
        }

        /// The same for a boat. deck: it has to carry somebody.
        public static Design SurpriseBoat(System.Random dice, Func<DesignPartDef, bool> have, Color colour, bool fierce = false, bool deck = false)
        {
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            DesignPartDef Any(PartSlot s) { var can = DesignParts.Boats.Where(p => p.slot == s && have(p) && !(fierce && (p.arm == Arm.Horn || p.arm == Arm.Gifts))).ToList(); return can[dice.Next(can.Count)]; }
            var d = new Design { kind = 1, main = colour, body = Array.IndexOf(DesignParts.Hulls, Any(PartSlot.Body)) };
            d.Put(Any(PartSlot.Moves).id).size = R(0.9f, 1.15f);
            d.Put(Any(PartSlot.Weapon).id, R(0.82f, 0.94f)).size = R(0.85f, 1.2f);
            if (deck) d.Put("ferry"); else if (dice.Next(5) > 0) d.Put(Any(PartSlot.Deck).id);
            if (dice.Next(5) > 0) d.Put(Any(PartSlot.Armour).id).size = R(0.85f, 1.2f);
            for (int i = dice.Next(4); i > 0; i--) d.Put(Any(PartSlot.Charm).id, dice.Next(2) == 0 ? R(0.84f, 0.97f) : R(0.03f, 0.14f), R(0f, 1f) < 0.3f ? 0f : R(40f, 75f)).size = R(0.8f, 1.3f);
            d.Glaze(dice, have);
            d.name = Name(dice);
            return d;
        }

        /// The same for an aircraft.
        public static Design SurpriseAir(System.Random dice, Func<DesignPartDef, bool> have, Color colour, bool fierce = false)
        {
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            DesignPartDef Any(PartSlot s) { var can = DesignParts.Planes.Where(p => p.slot == s && have(p) && !(fierce && (p.arm == Arm.Horn || p.arm == Arm.Gifts || p.arm == Arm.Smoke))).ToList(); return can[dice.Next(can.Count)]; }
            var d = new Design { kind = 2, main = colour, body = Array.IndexOf(DesignParts.Crafts, Any(PartSlot.Body)) };
            if (!d.Hangs || dice.Next(4) == 0) d.Put(Any(PartSlot.Wings).id).size = R(0.9f, 1.15f);
            d.Put(Any(PartSlot.Moves).id).size = R(0.9f, 1.15f);
            d.Put(Any(PartSlot.Weapon).id, R(0.76f, 0.88f)).size = R(0.85f, 1.15f);
            if (dice.Next(6) > 0) d.Put(Any(PartSlot.Tail).id).size = R(0.85f, 1.2f);
            for (int i = dice.Next(4); i > 0; i--) d.Put(Any(PartSlot.Charm).id, dice.Next(3) > 0 ? R(0.8f, 0.95f) : R(0.1f, 0.25f), R(0f, 1f) < 0.25f ? 0f : R(40f, 75f)).size = R(0.8f, 1.25f);
            d.Glaze(dice, have);
            d.name = Name(dice);
            return d;
        }
        /// The same for the great ship.
        public static Design SurpriseShip(System.Random dice, Func<DesignPartDef, bool> have, Color colour)
        {
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            DesignPartDef Any(PartSlot s) { var can = DesignParts.Ships.Where(p => p.slot == s && have(p)).ToList(); return can[dice.Next(can.Count)]; }
            var d = new Design { kind = 3, main = colour, body = Array.IndexOf(DesignParts.Arks, Any(PartSlot.Body)) };
            foreach (var s in new[] { PartSlot.Wings, PartSlot.Moves, PartSlot.Deck }) d.Put(Any(s).id).size = R(0.9f, 1.15f);
            for (int i = dice.Next(4); i > 0; i--) d.Put(Any(PartSlot.Charm).id, dice.Next(3) > 0 ? R(0.8f, 0.94f) : R(0.04f, 0.2f), R(0f, 1f) < 0.2f ? 0f : R(40f, 75f)).size = R(0.8f, 1.3f);
            d.Glaze(dice, have);
            d.name = Name(dice);
            return d;
        }
        public static Design SurpriseOf(int kind, System.Random dice, Func<DesignPartDef, bool> have, Color colour) => kind == 3 ? SurpriseShip(dice, have, colour) : kind == 1 ? SurpriseBoat(dice, have, colour) : kind == 2 ? SurpriseAir(dice, have, colour) : Surprise(dice, have, colour);

        static readonly string[] Front = { "Rum", "Tod", "Bram", "Clat", "Wob", "Grum", "Tum", "Snor", "Hob", "Puff", "Bum", "Trot" }, Back = { "bler", "ter", "dler", "kin", "bletop", "per", "mel", "nock", "ling", "ble" };
        public static string Name(System.Random dice) => Front[dice.Next(Front.Length)] + Back[dice.Next(Back.Length)];
    }
}

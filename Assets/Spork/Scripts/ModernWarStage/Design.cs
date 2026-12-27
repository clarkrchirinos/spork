using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// A part of a design: which, how far forward it sits (0 back, 1 front), how far round the body (charms: 0 on top, 90 at both sides), and how big it is.
    [Serializable]
    public class DesignPart
    {
        public string id;
        public float along = 0.5f, turn, size = 1f;
        public DesignPartDef Def => DesignParts.Of(id);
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
    public class Design
    {
        public string name = "";
        /// 0 a land vehicle, 1 a boat, 2 an aircraft, 3 the great ship; and which of the bodies there are for it.
        public int kind, body;
        public bool Boat => kind == 1;
        public bool Air => kind == 2;
        public bool Ship => kind == 3;
        /// Does a balloon hold it up?
        public bool Hangs => Air && Body.balloon;
        public List<DesignPart> parts = new List<DesignPart>();
        public Color main = new Color(0.2f, 0.7f, 0.7f), second = Wood;

        public static readonly Color Wood = new Color(0.52f, 0.34f, 0.21f);
        public const int Book = 6;
        /// Every vehicle costs the same, whatever is on it, and so does every boat and every aircraft. (The great ship costs nothing.)
        public static int PriceOf(int kind) => kind == 0 ? 2000 : kind == 1 ? 2500 : kind == 2 ? 5000 : 0;
        public const float Small = 0.75f, Big = 1.35f;

        public Design Clone() => JsonUtility.FromJson<Design>(JsonUtility.ToJson(this));
        public DesignPart In(PartSlot s) => parts.Find(p => p.Def?.slot == s);
        public DesignPartDef Body { get { var all = DesignParts.BodiesOf(kind); return all[Mathf.Clamp(body, 0, all.Length - 1)]; } }

        /// What a page of the book begins with: the plain body, with nothing on it. (The great ship is there from the start.)
        public static Design Plain(int kind, Color colour) => kind == 3 ? ShipStarter(colour) : new Design { kind = kind, name = kind == 1 ? "Waddler" : kind == 2 ? "Buzzer" : "Trundler", main = colour };

        /// A good one to begin with, ready to drive.
        public static Design First(Color colour)
        {
            var d = new Design { name = "Trundler", main = colour };
            d.Put("bigwheels"); d.Put("thrower", 0.62f); d.Put("kettle", 0.17f); d.Put("planks"); d.Put("eyes", 0.86f, 44f);
            return d;
        }

        /// Finished ones (they were in the book from the beginning before it began with a plain one): one that throws, a quick one, and one that breaks nothing.
        public static Design[] Starters(Color colour)
        {
            var quick = new Design { name = "Skitter", main = Color.Lerp(colour, new Color(1f, 0.93f, 0.75f), 0.35f) };
            quick.Put("wheels"); quick.Put("rattler", 0.6f); quick.Put("tread", 0.17f); quick.Put("pennant", 0.32f, 0f); quick.Put("eyes", 0.86f, 40f);
            var kind = new Design { name = "Tootler", main = colour, second = new Color(0.72f, 0.53f, 0.34f), body = 1 };
            kind.Put("bigwheels"); kind.Put("horn", 0.62f); kind.Put("kettle", 0.15f); kind.Put("scales"); kind.Put("lantern", 0.9f, 50f);
            return new[] { First(colour), quick, kind };
        }

        /// The same of boats: one that carries your vehicles over the sea, a quick one that throws, and one that breaks nothing.
        public static Design[] BoatStarters(Color colour)
        {
            var ferry = new Design { kind = 1, name = "Waddler", main = colour };
            ferry.Put("paddles"); ferry.Put("ferry"); ferry.Put("boat-rattler", 0.92f); ferry.Put("boat-planks"); ferry.Put("boat-eyes", 0.9f, 62f);
            var quick = new Design { kind = 1, name = "Splasher", main = Color.Lerp(colour, new Color(1f, 0.93f, 0.75f), 0.35f), body = 1 };
            quick.Put("sails"); quick.Put("boat-thrower", 0.84f); quick.Put("boat-pennant", 0.04f, 0f); quick.Put("boat-scales"); quick.Put("boat-eyes", 0.88f, 62f);
            var kindly = new Design { kind = 1, name = "Hooter", main = colour, second = new Color(0.72f, 0.53f, 0.34f) };
            kindly.Put("oars"); kindly.Put("boat-horn", 0.88f); kindly.Put("cabin"); kindly.Put("boat-lantern", 0.05f, 0f); kindly.Put("boat-shell", 0.95f, 50f);
            return new[] { ferry, quick, kindly };
        }

        /// The same of aircraft: one with a rattler, a slow one that drops stones, and one that only makes music.
        public static Design[] AirStarters(Color colour)
        {
            var first = new Design { kind = 2, name = "Buzzer", main = colour };
            first.Put("broadwings"); first.Put("puller"); first.Put("fishtail"); first.Put("air-rattler"); first.Put("air-eyes", 0.86f, 58f);
            var slow = new Design { kind = 2, name = "Drifter", main = Color.Lerp(colour, new Color(1f, 0.93f, 0.75f), 0.3f), body = 1 };
            slow.Put("pushers"); slow.Put("kitetail"); slow.Put("air-thrower", 0.86f); slow.Put("air-lantern", 0.06f, 0f); slow.Put("air-eyes", 0.88f, 64f);
            var kindly = new Design { kind = 2, name = "Warbler", main = colour, second = new Color(0.72f, 0.53f, 0.34f) };
            kindly.Put("twowings"); kindly.Put("puller"); kindly.Put("kitetail"); kindly.Put("air-horn"); kindly.Put("air-shell", 0.62f, 70f);
            return new[] { first, slow, kindly };
        }
        /// The great ship as it is until you change it.
        public static Design ShipStarter(Color colour)
        {
            var d = new Design { kind = 3, name = "Far Wanderer", main = colour };
            d.Put("ship-fans"); d.Put("ship-kettles"); d.Put("ship-lookout"); d.Put("ship-eyes", 0.88f, 62f);
            return d;
        }
        /// The same for a kind.
        public static Design[] StartersOf(int kind, Color colour) => kind == 3 ? new[] { ShipStarter(colour) } : kind == 1 ? BoatStarters(colour) : kind == 2 ? AirStarters(colour) : Starters(colour);

        /// Puts a part on, in the place of what was there. (A body is changed; charms come on top of each other, up to four.)
        public DesignPart Put(string id, float along = -1f, float turn = 30f)
        {
            var def = DesignParts.Of(id);
            if (def == null) return null;
            if (def.slot == PartSlot.Body) { body = Array.IndexOf(DesignParts.BodiesOf(kind), def); return null; }
            bool asked = along >= 0f;
            if (!asked && kind == 1) along = def.slot == PartSlot.Weapon ? 0.9f : def.slot == PartSlot.Charm ? 0.88f : 0.5f;
            if (!asked && kind == 2) along = def.slot == PartSlot.Weapon ? 0.8f : def.slot == PartSlot.Charm ? 0.84f : 0.5f;
            if (!asked && kind == 3) along = def.slot == PartSlot.Charm ? 0.88f : 0.5f;
            if (along < 0f) along = def.slot == PartSlot.Engine ? 0.17f : def.slot == PartSlot.Charm ? 0.8f : 0.6f;
            var p = new DesignPart { id = id, along = Mathf.Clamp01(along), turn = def.slot == PartSlot.Charm ? turn : 0f };
            if (def.slot == PartSlot.Charm) { while (parts.Count(q => q.Def?.slot == PartSlot.Charm) >= DesignParts.MostCharms) parts.Remove(In(PartSlot.Charm)); }
            else
            {
                var was = In(def.slot);
                if (was != null) { if (DesignParts.Slides(def.slot) && !asked) p.along = was.along; p.size = was.size; parts.Remove(was); }
            }
            parts.Add(p);
            return p;
        }

        /// What it needs before it can be built; null: nothing.
        public string Missing() => kind >= 2 ? Lacks() : kind == 1 ? In(PartSlot.Moves) == null ? "something that moves it" : In(PartSlot.Weapon) == null && Numbers().carries == 0 ? "a weapon or a deck" : null : In(PartSlot.Moves) == null ? In(PartSlot.Weapon) == null ? "wheels and a weapon" : "wheels" : In(PartSlot.Weapon) == null ? "a weapon" : null;

        string Lacks()
        {
            var all = new List<string>();
            if (Ship)
            {
                if (In(PartSlot.Wings) == null) all.Add("sails");
                if (In(PartSlot.Moves) == null) all.Add("an engine");
                if (In(PartSlot.Deck) == null) all.Add("a tower");
                return Listed(all);
            }
            if (!Hangs && In(PartSlot.Wings) == null) all.Add("wings");
            if (In(PartSlot.Moves) == null) all.Add("a propeller");
            if (In(PartSlot.Weapon) == null) all.Add("a weapon");
            return Listed(all);
        }
        static string Listed(List<string> all) => all.Count == 0 ? null : all.Count == 1 ? all[0] : string.Join(", ", all.Take(all.Count - 1)) + " and " + all[all.Count - 1];

        public DesignNumbers Numbers()
        {
            var b = Body;
            var n = new DesignNumbers { speed = b.speed, strength = b.strength, climb = b.climb, every = 1f, boat = kind == 1, air = kind == 2, ship = Ship, carries = b.carries };
            float more = 0f;
            n.work = b.work;
            n.price = PriceOf(kind);
            foreach (var p in parts)
            {
                var d = p.Def;
                if (d == null || d.slot == PartSlot.Body) continue;
                // (A bigger one does more, weighs more and takes longer to build.)
                float s = p.size;
                n.speed += d.speed * s - (s - 1f) * 0.6f;
                n.strength += d.strength * s;
                n.climb += d.climb * s;
                n.work += d.work * s;
                if (d.arm != Arm.None) { n.arm = d.arm; n.hit = d.hit * s; n.every = d.every * Mathf.Lerp(1f, s, 0.45f); n.reach = d.arm == Arm.Ram ? d.reach : d.reach * Mathf.Lerp(1f, s, 0.35f); }
                else more += d.reach * s;
                n.quills |= d.Model == "quills";
                n.carries += d.carries;
            }
            if (Ship) (n.reach, n.speed) = (Mathf.Max(1f, b.reach + more), Mathf.Clamp(n.speed, 1f, 12.5f));
            // (Without a weapon there is nothing that could reach further; a ram has to touch.)
            if (n.arm != Arm.None && n.arm != Arm.Ram) n.reach += more;
            if (!Ship) n.speed = kind == 2 ? Mathf.Clamp(n.speed, 7f, 27f) : kind == 1 ? Mathf.Clamp(n.speed, 5f, 17f) : Mathf.Clamp(n.speed, 2.4f, 13f);
            n.strength = Mathf.Max(Ship ? 10f : 30f, n.strength);
            n.climb = Mathf.Clamp(n.climb, 0.05f, 1f);
            return n;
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
            d.name = Name(dice);
            return d;
        }
        public static Design SurpriseOf(int kind, System.Random dice, Func<DesignPartDef, bool> have, Color colour) => kind == 3 ? SurpriseShip(dice, have, colour) : kind == 1 ? SurpriseBoat(dice, have, colour) : kind == 2 ? SurpriseAir(dice, have, colour) : Surprise(dice, have, colour);

        static readonly string[] Front = { "Rum", "Tod", "Bram", "Clat", "Wob", "Grum", "Tum", "Snor", "Hob", "Puff", "Bum", "Trot" }, Back = { "bler", "ter", "dler", "kin", "bletop", "per", "mel", "nock", "ling", "ble" };
        public static string Name(System.Random dice) => Front[dice.Next(Front.Length)] + Back[dice.Next(Back.Length)];
    }
}

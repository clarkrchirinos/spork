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
        /// Metres a second, how much it takes, how far it reaches, how well it climbs (0..1), and what it costs.
        public float speed, strength, reach, climb;
        public int price;
        public Arm arm;
        /// What a shot breaks, and the seconds between two.
        public float hit, every;
        public bool quills;
        public bool Kind => arm == Arm.Horn || arm == Arm.Gifts;
        /// What it breaks in a second.
        public float Damage => Kind || every <= 0f ? 0f : hit / every;

        public static readonly string[] BarNames = { "Speed", "Strength", "Damage", "Reach", "Climbing", "Price" };
        public float Bar(int i) => Mathf.Clamp01(i switch
        {
            0 => (speed - 1.5f) / 11.5f, 1 => strength / 270f, 2 => Damage / 22f, 3 => reach / 34f, 4 => climb, _ => price / 95f
        });
        /// 0 gentle slopes, 1 hills, 2 nearly everything (see SeaWays).
        public int Grade => climb < 0.36f ? 0 : climb < 0.62f ? 1 : 2;
    }

    /// Something you designed: so far only land vehicles. (Its size next to others is always the same, whatever is on it.)
    [Serializable]
    public class Design
    {
        public string name = "";
        /// Which of the bodies.
        public int body;
        public List<DesignPart> parts = new List<DesignPart>();
        public Color main = new Color(0.2f, 0.7f, 0.7f), second = Wood;

        public static readonly Color Wood = new Color(0.52f, 0.34f, 0.21f);
        public const int Book = 6;
        public const float Small = 0.75f, Big = 1.35f;

        public Design Clone() => JsonUtility.FromJson<Design>(JsonUtility.ToJson(this));
        public DesignPart In(PartSlot s) => parts.Find(p => p.Def?.slot == s);
        public DesignPartDef Body => DesignParts.Bodies[Mathf.Clamp(body, 0, DesignParts.Bodies.Length - 1)];

        /// The one that is in the book from the beginning.
        public static Design First(Color colour)
        {
            var d = new Design { name = "Trundler", main = colour };
            d.Put("bigwheels"); d.Put("thrower", 0.62f); d.Put("kettle", 0.17f); d.Put("planks"); d.Put("eyes", 0.86f, 44f);
            return d;
        }

        /// What is in the book from the beginning: one that throws, a quick one, and one that breaks nothing.
        public static Design[] Starters(Color colour)
        {
            var quick = new Design { name = "Skitter", main = Color.Lerp(colour, new Color(1f, 0.93f, 0.75f), 0.35f) };
            quick.Put("wheels"); quick.Put("rattler", 0.6f); quick.Put("tread", 0.17f); quick.Put("pennant", 0.32f, 0f); quick.Put("eyes", 0.86f, 40f);
            var kind = new Design { name = "Tootler", main = colour, second = new Color(0.72f, 0.53f, 0.34f), body = 1 };
            kind.Put("bigwheels"); kind.Put("horn", 0.62f); kind.Put("kettle", 0.15f); kind.Put("scales"); kind.Put("lantern", 0.9f, 50f);
            return new[] { First(colour), quick, kind };
        }

        /// Puts a part on, in the place of what was there. (A body is changed; charms come on top of each other, up to four.)
        public DesignPart Put(string id, float along = -1f, float turn = 30f)
        {
            var def = DesignParts.Of(id);
            if (def == null) return null;
            if (def.slot == PartSlot.Body) { body = Array.IndexOf(DesignParts.Bodies, def); return null; }
            if (along < 0f) along = def.slot == PartSlot.Engine ? 0.17f : def.slot == PartSlot.Charm ? 0.8f : 0.6f;
            var p = new DesignPart { id = id, along = Mathf.Clamp01(along), turn = def.slot == PartSlot.Charm ? turn : 0f };
            if (def.slot == PartSlot.Charm) { while (parts.Count(q => q.Def?.slot == PartSlot.Charm) >= DesignParts.MostCharms) parts.Remove(In(PartSlot.Charm)); }
            else
            {
                var was = In(def.slot);
                if (was != null) { if (DesignParts.Slides(def.slot) && along == 0.6f) p.along = was.along; p.size = was.size; parts.Remove(was); }
            }
            parts.Add(p);
            return p;
        }

        /// What it needs before it can be built; null: nothing.
        public string Missing() => In(PartSlot.Moves) == null ? In(PartSlot.Weapon) == null ? "wheels and a weapon" : "wheels" : In(PartSlot.Weapon) == null ? "a weapon" : null;

        public DesignNumbers Numbers()
        {
            var b = Body;
            var n = new DesignNumbers { speed = b.speed, strength = b.strength, climb = b.climb, every = 1f };
            float price = b.price, more = 0f;
            foreach (var p in parts)
            {
                var d = p.Def;
                if (d == null || d.slot == PartSlot.Body) continue;
                // (A bigger one does more, weighs more and costs more.)
                float s = p.size;
                n.speed += d.speed * s - (s - 1f) * 0.6f;
                n.strength += d.strength * s;
                n.climb += d.climb * s;
                price += d.price * s;
                if (d.arm != Arm.None) { n.arm = d.arm; n.hit = d.hit * s; n.every = d.every * Mathf.Lerp(1f, s, 0.45f); n.reach = d.arm == Arm.Ram ? d.reach : d.reach * Mathf.Lerp(1f, s, 0.35f); }
                else more += d.reach * s;
                n.quills |= d.id == "quills";
            }
            // (Without a weapon there is nothing that could reach further; a ram has to touch.)
            if (n.arm != Arm.None && n.arm != Arm.Ram) n.reach += more;
            n.speed = Mathf.Clamp(n.speed, 2.4f, 13f);
            n.strength = Mathf.Max(30f, n.strength);
            n.climb = Mathf.Clamp(n.climb, 0.05f, 1f);
            n.price = Mathf.RoundToInt(price);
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

        static readonly string[] Front = { "Rum", "Tod", "Bram", "Clat", "Wob", "Grum", "Tum", "Snor", "Hob", "Puff", "Bum", "Trot" }, Back = { "bler", "ter", "dler", "kin", "bletop", "per", "mel", "nock", "ling", "ble" };
        public static string Name(System.Random dice) => Front[dice.Next(Front.Length)] + Back[dice.Next(Back.Length)];
    }
}

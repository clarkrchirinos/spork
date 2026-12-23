using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Spork.WarStage
{
    public enum GunType { Pistol, Sniper, Shotgun, Fast }
    public enum GunSlot { Barrel, Grip, Powder, Stock, Sight, Muzzle, Charm }
    public enum GunStat { Damage, Reach, Shots, Zoom, Gap, Reload, Spread, Kick, Loud, Weight }

    /// What a gun can do.
    public struct GunNumbers
    {
        /// Of one pellet; up to how far it does all of that; between two shots and to reload (seconds).
        public float damage, reach, gap, reload;
        /// How far shots stray (1: like the plain pistol), how much more of that from the hip, how much the view jumps, how loud,
        /// how heavy, and how close the view comes when aiming.
        public float spread, hip, kick, loud, weight, zoom;
        public int shots, pellets;
        /// It goes on shooting while the button is held.
        public bool goesOn;

        public float Of(GunStat s) => s switch
        {
            GunStat.Damage => damage, GunStat.Reach => reach, GunStat.Shots => shots, GunStat.Zoom => zoom, GunStat.Gap => gap,
            GunStat.Reload => reload, GunStat.Spread => spread, GunStat.Kick => kick, GunStat.Loud => loud, _ => weight,
        };

        /// What is left of the damage this far away: beyond its reach less and less, down to a third.
        public float DamageAt(float far) => damage * Mathf.Lerp(1f, 0.33f, (far - reach) / reach);
        /// A heavy gun slows you down.
        public float Speed => 1f / (1f + 0.2f * Mathf.Max(-0.4f, weight - 1f));

        public static readonly string[] BarNames = { "Damage", "Reach", "Speed", "Steady", "Quiet", "Light" };
        /// The bars in the maker: a full one is always good.
        public float Bar(int i) => Mathf.Clamp01(i switch
        {
            0 => Mathf.Sqrt(damage * pellets / 130f),
            1 => Mathf.Sqrt(reach / 190f),
            2 => Mathf.Sqrt(1f / gap / 15f),
            3 => 1f / (0.75f + 0.75f * spread + 0.22f * kick),
            4 => 0.62f / (0.25f + 0.75f * loud),
            _ => 0.8f / (0.3f + 0.7f * weight),
        });
    }

    /// One part on a gun: where along the gun it is (0 at the back, 1 at the front), how far it is turned round it, and its size.
    [Serializable]
    public class GunPart
    {
        public string id;
        public float along = 0.5f, turn, size = 1f;
        public GunPartDef Def => GunParts.Get(id);
        public GunPart Clone() => (GunPart)MemberwiseClone();
    }

    /// A gun as you built it: its type, its parts (one of each kind) and its two colours.
    [Serializable]
    public class GunDesign
    {
        public const float Small = 0.7f, Big = 1.4f;
        public GunType type;
        public List<GunPart> parts = new List<GunPart>();
        public Color a = Wood, b = Color.white;
        public static readonly Color Wood = new Color(0.5f, 0.31f, 0.18f);

        public GunDesign Clone() => JsonUtility.FromJson<GunDesign>(JsonUtility.ToJson(this));
        public GunPart In(GunSlot slot) => parts.Find(p => p.Def != null && p.Def.slot == slot);
        public void Take(GunSlot slot) => parts.RemoveAll(p => p.Def == null || p.Def.slot == slot);
        public GunPart Put(string id, float along = 0.5f)
        {
            Take(GunParts.Get(id).slot);
            var p = new GunPart { id = id, along = Mathf.Clamp01(along) };
            parts.Add(p);
            return p;
        }

        public static string NameOf(GunType t) => t switch { GunType.Sniper => "Sniper", GunType.Shotgun => "Shotgun", GunType.Fast => "Submachine gun", _ => "Pistol" };

        /// The type without any parts.
        static GunNumbers Base(GunType t) => t switch
        {
            GunType.Sniper => new GunNumbers { damage = 80f, reach = 110f, gap = 1.1f, reload = 2.6f, spread = 0.35f, hip = 6f, kick = 4f, loud = 2.8f, weight = 1.8f, zoom = 1.9f, shots = 3, pellets = 1 },
            GunType.Shotgun => new GunNumbers { damage = 9f, reach = 11f, gap = 0.75f, reload = 2.4f, spread = 1.3f, hip = 1f, kick = 3.4f, loud = 2f, weight = 1.5f, zoom = 0.9f, shots = 4, pellets = 9 },
            GunType.Fast => new GunNumbers { damage = 10f, reach = 22f, gap = 0.09f, reload = 2.1f, spread = 1.6f, hip = 1f, kick = 0.6f, loud = 1.5f, weight = 1.25f, zoom = 1f, shots = 30, pellets = 1, goesOn = true },
            _ => new GunNumbers { damage = 22f, reach = 32f, gap = 0.24f, reload = 1.5f, spread = 1f, hip = 1f, kick = 1.5f, loud = 1f, weight = 1f, zoom = 1f, shots = 8, pellets = 1 },
        };

        public GunNumbers Numbers()
        {
            var n = Base(type);
            float shots = n.shots;
            foreach (var p in parts)
                foreach (var (stat, by) in p.Def?.does ?? Array.Empty<(GunStat, float)>())
                {
                    // (A bigger part does more of everything, good and bad.)
                    float k = Mathf.Pow(by, p.size);
                    switch (stat)
                    {
                        case GunStat.Damage: n.damage *= k; break;
                        case GunStat.Reach: n.reach *= k; break;
                        case GunStat.Shots: shots *= k; break;
                        case GunStat.Zoom: n.zoom *= k; break;
                        case GunStat.Gap: n.gap *= k; break;
                        case GunStat.Reload: n.reload *= k; break;
                        case GunStat.Spread: n.spread *= k; break;
                        case GunStat.Kick: n.kick *= k; break;
                        case GunStat.Loud: n.loud *= k; break;
                        case GunStat.Weight: n.weight *= k; break;
                    }
                }
            n.shots = Mathf.Max(1, Mathf.RoundToInt(shots));
            return n;
        }

        public static readonly (GunSlot slot, string words)[] Needed = { (GunSlot.Barrel, "a barrel"), (GunSlot.Grip, "a grip"), (GunSlot.Powder, "something for the powder") };
        /// What it still needs before it can shoot, in words; empty: it is finished.
        public string Missing()
        {
            var w = Needed.Where(n => In(n.slot) == null).Select(n => n.words).ToList();
            return w.Count == 0 ? "" : w.Count == 1 ? w[0] : string.Join(", ", w.Take(w.Count - 1)) + " and " + w[w.Count - 1];
        }
        public bool Finished => Missing() == "";

        /// A gun with the needed parts and a sight, ready to shoot (for the checks).
        public static GunDesign Ready(GunType t, Color colour)
        {
            var d = new GunDesign { type = t, b = colour };
            d.Put(t == GunType.Sniper ? "long" : "short");
            d.Put(t == GunType.Shotgun ? "bone" : "stick");
            d.Put(t == GunType.Fast ? "drum" : "pouch");
            d.Put("teeth");
            if (t != GunType.Pistol) d.Put("plank");
            return d;
        }
    }

    /// A kind of part: what it is called and what it does to the gun's numbers (times this much).
    public class GunPartDef
    {
        public string id, name, about;
        public GunSlot slot;
        /// There from the start; the others are found.
        public bool start;
        public (GunStat stat, float by)[] does;
    }

    public static class GunParts
    {
        /// Until there are camps and towns to find parts in, none has a padlock.
        public static bool AllOpen = true;

        public static readonly (GunSlot slot, string name)[] Slots =
        {
            (GunSlot.Barrel, "Barrels"), (GunSlot.Grip, "Grips"), (GunSlot.Powder, "Powder"), (GunSlot.Stock, "Stocks"), (GunSlot.Sight, "Sights"), (GunSlot.Muzzle, "Muzzles"), (GunSlot.Charm, "Charms"),
        };

        static GunPartDef Def(GunSlot slot, string id, string name, bool start, string about, params (GunStat, float)[] does) => new GunPartDef { slot = slot, id = id, name = name, start = start, about = about, does = does };

        public static readonly GunPartDef[] All =
        {
            Def(GunSlot.Barrel, "short", "Short barrel", true, "Quick to carry, but shots don't go as far.", (GunStat.Weight, 0.85f), (GunStat.Reach, 0.85f)),
            Def(GunSlot.Barrel, "long", "Long barrel", true, "Reaches far and shoots straight. Heavy.", (GunStat.Reach, 1.35f), (GunStat.Spread, 0.8f), (GunStat.Weight, 1.25f)),
            Def(GunSlot.Barrel, "wide", "Wide barrel", false, "Hits hard, but shots stray.", (GunStat.Damage, 1.25f), (GunStat.Spread, 1.25f)),
            Def(GunSlot.Barrel, "twin", "Twin barrel", false, "Shoots faster. Jumps more.", (GunStat.Gap, 0.75f), (GunStat.Kick, 1.3f), (GunStat.Weight, 1.1f)),
            Def(GunSlot.Grip, "stick", "Stick grip", true, "Very light. Jumps a bit more.", (GunStat.Weight, 0.9f), (GunStat.Kick, 1.15f)),
            Def(GunSlot.Grip, "bone", "Bone grip", true, "Heavy, so the gun stays down.", (GunStat.Kick, 0.7f), (GunStat.Weight, 1.12f)),
            Def(GunSlot.Grip, "shell", "Shell grip", false, "Quick to reload, slippery to hold.", (GunStat.Reload, 0.8f), (GunStat.Spread, 1.12f)),
            Def(GunSlot.Grip, "wrapped", "Wrapped grip", false, "Steady. Shoots a little slower.", (GunStat.Spread, 0.8f), (GunStat.Gap, 1.12f)),
            Def(GunSlot.Powder, "pouch", "Powder pouch", true, "Reloads fast, with a little less powder in every shot.", (GunStat.Reload, 0.8f), (GunStat.Damage, 0.93f)),
            Def(GunSlot.Powder, "jar", "Clay jar", true, "Holds more. Heavier.", (GunStat.Shots, 1.4f), (GunStat.Weight, 1.12f)),
            Def(GunSlot.Powder, "drum", "Shell drum", false, "Holds a lot. Slow to reload.", (GunStat.Shots, 1.9f), (GunStat.Reload, 1.35f)),
            Def(GunSlot.Powder, "ember", "Ember crystal", false, "Burns hot: more damage, and louder.", (GunStat.Damage, 1.2f), (GunStat.Loud, 1.35f)),
            Def(GunSlot.Stock, "plank", "Plank stock", true, "Rests on your shoulder, so it jumps less.", (GunStat.Kick, 0.65f), (GunStat.Weight, 1.12f)),
            Def(GunSlot.Stock, "hoop", "Hoop stock", true, "Steadier. It gets in the way of reloading.", (GunStat.Spread, 0.85f), (GunStat.Reload, 1.1f)),
            Def(GunSlot.Stock, "cushion", "Soft stock", false, "Soft and very steady. Heavy.", (GunStat.Spread, 0.75f), (GunStat.Kick, 0.8f), (GunStat.Weight, 1.22f)),
            Def(GunSlot.Stock, "horn", "Horn stock", false, "Shoots faster. Jumps more.", (GunStat.Gap, 0.85f), (GunStat.Kick, 1.2f)),
            Def(GunSlot.Sight, "teeth", "Two teeth", true, "Helps you aim. A little heavier.", (GunStat.Spread, 0.88f), (GunStat.Weight, 1.04f)),
            Def(GunSlot.Sight, "ring", "Ring", true, "See closer. A little slower to shoot.", (GunStat.Zoom, 1.25f), (GunStat.Gap, 1.06f)),
            Def(GunSlot.Sight, "crystal", "Crystal eye", false, "See much closer. Heavy.", (GunStat.Zoom, 1.8f), (GunStat.Weight, 1.14f)),
            Def(GunSlot.Sight, "stalks", "Eye stalks", false, "They look where you shoot. Slow to reload.", (GunStat.Spread, 0.78f), (GunStat.Reload, 1.12f)),
            Def(GunSlot.Muzzle, "stones", "Stone rings", true, "Steadier. A bit heavy.", (GunStat.Spread, 0.85f), (GunStat.Weight, 1.1f)),
            Def(GunSlot.Muzzle, "moss", "Moss", true, "Very quiet. Shots don't go as far.", (GunStat.Loud, 0.45f), (GunStat.Reach, 0.85f)),
            Def(GunSlot.Muzzle, "trumpet", "Trumpet", false, "Hits harder. Everybody hears it.", (GunStat.Damage, 1.15f), (GunStat.Loud, 1.5f)),
            Def(GunSlot.Muzzle, "crown", "Tooth crown", false, "Jumps much less. Louder.", (GunStat.Kick, 0.65f), (GunStat.Loud, 1.25f)),
            Def(GunSlot.Charm, "feather", "Feathers", true, "Only for looks."),
            Def(GunSlot.Charm, "tooth", "Lucky tooth", true, "Only for looks."),
            Def(GunSlot.Charm, "bell", "Bell", false, "Only for looks."),
            Def(GunSlot.Charm, "flower", "Flower", false, "Only for looks."),
        };

        static readonly Dictionary<string, GunPartDef> byId = All.ToDictionary(d => d.id);
        public static GunPartDef Get(string id) => id != null && byId.TryGetValue(id, out var d) ? d : null;
        public static bool Slides(GunSlot s) => s == GunSlot.Grip || s == GunSlot.Powder || s == GunSlot.Sight || s == GunSlot.Charm;
        public static bool Turns(GunSlot s) => s == GunSlot.Powder || s == GunSlot.Charm;
        /// Is more of this good?
        public static bool MoreIsGood(GunStat s) => s <= GunStat.Zoom;
    }
}

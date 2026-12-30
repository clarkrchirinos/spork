using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.Fish;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// One kind of animal that lives on a planet: how it is made, how big it is, how it gets about and what it is like.
    public class BeastKind
    {
        public enum Way { Grazes, Hops, Strides, Trundles, Crawls, Winds, Floats }
        public CreatureDesign design;
        public string name;
        public Way way;
        /// Against your own creature's stage of life: 1 is as it is made.
        public float size;
        public bool fierce;
        public int many, number;
        /// It belongs to the Smother; how fast it is against others of its size; how tall it is (meters, 0: as its size says); and its arms reach forward.
        public bool felt, arms;
        public float pace = 1f, tall;
        public bool Giant => size > 3f;
        /// Its eyes stand on stalks.
        public bool Stalks => design.parts.Exists(p => p.id == "eye_stalk");
        public string About => (Giant ? "a giant that " : size < 0.8f ? "a small one that " : "it ") + way switch
        {
            Way.Grazes => "grazes in herds", Way.Hops => "hops about", Way.Strides => "strides on long legs", Way.Trundles => "trundles under its armor",
            Way.Crawls => "crawls on many legs", Way.Winds => "winds along the ground", _ => "floats through the air",
        } + (fierce ? ", and it is fierce" : "");
    }

    /// The animals of every planet that can bear life, designed out of the planet's own number: the same planet always has the same ones.
    public static class BeastKinds
    {
        static readonly Dictionary<(int, Vector3, PlanetKind, float), List<BeastKind>> known = new Dictionary<(int, Vector3, PlanetKind, float), List<BeastKind>>();

        /// All that live there: its own, and those that came along with you.
        public static List<BeastKind> Of(PlanetPlan p)
        {
            var own = Native(p);
            if (p.guests == null || p.guests.Count == 0) return own;
            var all = new List<BeastKind>(own);
            all.AddRange(p.guests);
            return all;
        }
        /// Those that have always lived there.
        public static List<BeastKind> Native(PlanetPlan p)
        {
            p = p.born ?? p;
            var key = (p.Key, p.seed, p.kind, p.life);
            if (!known.TryGetValue(key, out var l)) { if (known.Count > 60) known.Clear(); known[key] = l = Make(p); }
            return l;
        }

        // ---------- Those of the Smother ----------

        static CreatureDesign Felted(CreatureDesign d, string name)
        {
            var f = d.Clone();
            (f.felted, f.name, f.bodyColor, f.accentColor) = (true, name, Smother.Black, Smother.Dark);
            return f;
        }
        /// An animal that the Smother has taken: slow, and after you. (Nothing for the book of finds.)
        public static BeastKind Taken(BeastKind k)
        {
            string name = "Smother " + char.ToLower(k.name[0]) + k.name.Substring(1);
            return new BeastKind { design = Felted(k.design, name), name = name, way = k.way, size = k.size, many = k.Giant ? 1 : Mathf.Min(k.many, 4), number = -1, fierce = true, felt = true, pace = 0.62f };
        }
        /// One of a people that prays to it.
        public static BeastKind Smombie(People p) => new BeastKind { design = Felted(p.body, "Smombie"), name = "Smombie", way = BeastKind.Way.Grazes, size = 1f, number = -1, fierce = true, felt = true, arms = true, pace = 0.55f, tall = p.plan.tall };
        /// Somebody who comes along to help you.
        public static BeastKind Fighter(People p) => new BeastKind { design = p.body, name = "Fighter of " + p.Those, way = BeastKind.Way.Grazes, size = 1f, number = -1, pace = 1.5f, tall = p.plan.tall };

        static BeastKind warden;
        /// What stands up round its roots: a heavy thing of felt on four legs, with three lamps on stalks.
        public static BeastKind Warden
        {
            get
            {
                if (warden != null) return warden;
                var d = new CreatureDesign { bodyTexture = BodyTexture.Smooth };
                d.Form(0.3f, 0.3f, 0.5f, 0.42f, 0.46f, 0.34f, 0.5f, 0.56f, 0.16f, 0.46f, 0.5f, 0.04f, 0.3f, 0.3f, 0f, 0.14f, 0.13f, 0.02f);
                d.Add("maw", 1f, 0f, 1.25f);
                d.AddPair("eye_stalk", 0.9f, 34f, 1.5f);
                d.Add("eye_stalk", 0.84f, 0f, 1.9f);
                foreach (float at in new[] { 0.68f, 0.3f })
                {
                    var l = d.AddLegs(at, 122f, "foot_plain");
                    d.ShapeLeg(l.uid, new Vector3(0.22f, -0.3f, 0.1f), new Vector3(0.26f, -0.62f, 0f));
                    l.thickness = d.FindLeg(l.pairUid).thickness = 2f;
                }
                for (int i = 0; i < 4; i++) d.Add("backspikes", 0.72f - i * 0.16f, 0f, 1.5f - i * 0.2f);
                return warden = new BeastKind { design = Felted(d, "Warden"), name = "Warden", way = BeastKind.Way.Trundles, size = 1.3f, number = -1, fierce = true, felt = true, pace = 0.8f };
            }
        }

        static List<BeastKind> Make(PlanetPlan p)
        {
            var all = new List<BeastKind>();
            if (!p.Bears || p.home) return all;
            var dice = new System.Random(p.Key * 7919 + (int)(p.seed.x * 1000f) + 13);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
            bool rich = p.life > 0.4f;
            // From the smallest to the biggest; where little grows there are only two.
            var ways = new List<BeastKind.Way>((BeastKind.Way[])System.Enum.GetValues(typeof(BeastKind.Way)));
            BeastKind.Way Pick(params BeastKind.Way[] from)
            {
                for (int i = 0; ; i++) { var w = from[dice.Next(from.Length)]; if (ways.Contains(w) || i > 20) { ways.Remove(w); return w; } }
            }
            int fierce = R(0f, 1f) < 0.45f ? 1 : -1;
            void Add(BeastKind.Way way, float size, int many)
            {
                int n = all.Count;
                var d = Design(way, size, p, n, dice);
                bool bad = n == fierce && size < 3f && way != BeastKind.Way.Floats;
                if (way != BeastKind.Way.Crawls) Stalk(d, new System.Random(p.Key * 613 + n * 37 + (int)(p.seed.z * 1000f)));
                if (bad) Teeth(d);
                string name = Name(p, way, size, dice);
                for (int i = 0; i < 9 && all.Exists(o => o.name == name); i++) name = Name(p, way, size, dice);
                d.name = name;
                all.Add(new BeastKind { design = d, name = name, way = way, size = size, many = many, number = n, fierce = bad });
            }
            const BeastKind.Way graze = BeastKind.Way.Grazes, hop = BeastKind.Way.Hops, stride = BeastKind.Way.Strides, trundle = BeastKind.Way.Trundles, crawl = BeastKind.Way.Crawls, wind = BeastKind.Way.Winds, fly = BeastKind.Way.Floats;
            Add(Pick(hop, trundle, hop, crawl), R(0.4f, 0.72f), rich ? 5 + dice.Next(3) : 4);
            if (rich) Add(Pick(graze, stride, crawl, wind, trundle), R(1.1f, 2f), 3 + dice.Next(2));
            Add(Pick(graze, stride, trundle, graze), rich ? R(4.2f, 7.5f) : R(2.4f, 5f), 1 + dice.Next(2));
            if (rich && R(0f, 1f) < 0.8f) { bool air = p.air > 0.6f && R(0f, 1f) < 0.75f; Add(air ? fly : Pick(wind, hop, crawl, stride), air ? R(0.8f, 3.4f) : R(0.8f, 2.6f), 2 + dice.Next(3)); }
            return all;
        }

        // ---------- Their names ----------

        static readonly string[] Hops = { "Skipper", "Bouncer", "Springtoe", "Tumbler", "Flicker" }, Grazes = { "Browser", "Mumbler", "Meadower", "Longneck", "Plodder" }, Strides = { "Stilt", "Wader", "Tallfoot", "Pacer", "Spindle" },
            Trundles = { "Boulderback", "Shellwalker", "Knobble", "Trundler", "Shieldling" }, Crawls = { "Manyleg", "Scuttler", "Ripple", "Combfoot", "Creeper" }, Winds = { "Ribbon", "Coiler", "Slider", "Looper", "Winder" }, Floats = { "Drifter", "Skyfin", "Glider", "Kite", "Cloudswimmer" };

        static string Name(PlanetPlan p, BeastKind.Way way, float size, System.Random dice)
        {
            var first = p.kind switch
            {
                PlanetKind.Sea => new[] { "Shore", "Tide", "Foam", "Island" }, PlanetKind.Desert => new[] { "Dune", "Sand", "Noon", "Dust" }, PlanetKind.Ice => new[] { "Frost", "Snow", "Blue", "Hoar" },
                PlanetKind.Moss => new[] { "Moss", "Fern", "Dew", "Green" }, PlanetKind.Reef => new[] { "Coral", "Shell", "Lagoon", "Salt" }, PlanetKind.Amber => new[] { "Amber", "Honey", "Resin", "Gold" },
                PlanetKind.Glow => new[] { "Lantern", "Dusk", "Glimmer", "Evening" }, PlanetKind.Bloom => new[] { "Petal", "Blossom", "Pollen", "Meadow" }, PlanetKind.Marsh => new[] { "Reed", "Mist", "Bog", "Puddle" },
                PlanetKind.Spring => new[] { "Steam", "Rainbow", "Warmwater", "Pool" }, _ => new[] { "Stone", "Pale", "Lone", "Far" },
            };
            var then = way switch { BeastKind.Way.Hops => Hops, BeastKind.Way.Grazes => Grazes, BeastKind.Way.Strides => Strides, BeastKind.Way.Trundles => Trundles, BeastKind.Way.Crawls => Crawls, BeastKind.Way.Winds => Winds, _ => Floats };
            return (size > 3f ? new[] { "Great ", "Towering ", "Old " }[dice.Next(3)] : "") + first[dice.Next(first.Length)] + " " + then[dice.Next(then.Length)];
        }

        // ---------- How they are made ----------

        /// Some have their eyes on stalks: two tall ones, a third in the middle, or two big and two small ones. (With dice of their own, so that
        /// all the rest of the animal stays as it was.)
        static void Stalk(CreatureDesign d, System.Random dice)
        {
            float R(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
            if (R(0f, 1f) > 0.38f) return;
            float size = R(1.15f, 1.75f), apart = R(20f, 38f), along = 1f;
            foreach (var x in d.parts)
            {
                if (CreaturePartCatalog.Get(x.id).group != CreaturePartGroup.Eyes) continue;
                (x.id, x.scale, x.around, along) = ("eye_stalk", size, Mathf.Sign(Mathf.DeltaAngle(0f, x.around)) * apart, x.along);
            }
            bool crowned = d.parts.Exists(x => x.id == "horn");
            int more = dice.Next(3);
            if (more == 1 && !crowned) d.Add("eye_stalk", Mathf.Max(0.05f, along - 0.05f), 0f, size * 1.2f);
            if (more == 2) d.AddPair("eye_stalk", Mathf.Max(0.05f, along - 0.015f), apart + 38f, size * 0.62f);
        }

        static void Teeth(CreatureDesign d)
        {
            var mouth = d.parts.Find(x => CreaturePartCatalog.Get(x.id).group == CreaturePartGroup.Mouth);
            if (mouth != null) mouth.id = "maw";
            foreach (var x in d.parts) if (CreaturePartCatalog.Get(x.id).group == CreaturePartGroup.Eyes && x.id != "eye_stalk") x.id = "eye_reptile";
        }

        static CreatureDesign Design(BeastKind.Way way, float size, PlanetPlan p, int number, System.Random dice)
        {
            float R(float a, float b) => Mathf.Lerp(a, b, (float)dice.NextDouble());
            string One(params string[] of) => of[dice.Next(of.Length)];
            // Colors that stand out from the ground, each kind its own.
            Color.RGBToHSV(p.mid, out float ground, out _, out float bright);
            float hue = Mathf.Repeat(ground + new[] { 0.5f, 0.3f, 0.66f, 0.16f }[number % 4] + R(-0.07f, 0.07f), 1f);
            float light = bright > 0.7f ? R(0.42f, 0.7f) : R(0.78f, 0.98f);
            var body = Color.HSVToRGB(hue, R(0.45f, 0.82f), light);
            var accent = Color.HSVToRGB(Mathf.Repeat(hue + new[] { 0.09f, 0.45f, -0.12f, 0.55f }[dice.Next(4)], 1f), R(0.5f, 0.9f), light > 0.7f ? R(0.25f, 0.55f) : R(0.8f, 1f));
            var d = new CreatureDesign { bodyColor = body, accentColor = accent, pattern = (CreaturePattern)(2 + dice.Next(5)), bodyTexture = way == BeastKind.Way.Trundles && dice.Next(2) == 0 ? BodyTexture.Polygon : dice.Next(2) == 0 ? BodyTexture.Smooth : BodyTexture.Normal };

            float Cap(int i) => Mathf.Max(d.sections[i].width, d.sections[i].height) * (i == 0 ? 0.95f : 1.1f);
            float Long() => Cap(0) + (d.sections.Count - 1) * FishDesign.Gap + Mathf.Max(0.2f, Cap(d.sections.Count - 1));
            float At(float section) => 1f - (Cap(0) + section * FishDesign.Gap) / Long();
            void Face(string mouth, string eye, float eyeSize, float around) { d.Add(mouth, 1f, 0f); d.AddPair(eye, 1f - Cap(0) * 0.72f / Long(), around, eyeSize); }
            void Legs(float section, float around, string foot, float length, float thick, float back = 0.12f, float outward = 0.12f)
            {
                var l = d.AddLegs(At(section), around, foot);
                d.ShapeLeg(l.uid, new Vector3(outward * 0.8f, -length * 0.48f, back), new Vector3(outward, -length, 0f));
                l.thickness = thick;
                d.FindLeg(l.pairUid).thickness = thick;
                d.lift = 0f;
            }
            void Top(string id, float section, float s = 1f) => d.Add(id, At(section), 0f, s);
            void Pair(string id, float section, float around, float s = 1f) => d.AddPair(id, At(section), around, s);
            void Tail(string id, float s = 1f) => d.Add(id, 0f, 0f, s);
            string eyes = One("eye_blue", "eye_brown", "eye_green", "eye_stalk");
            float fat = R(0.85f, 1.2f);
            switch (way)
            {
                case BeastKind.Way.Grazes:
                {
                    float neck = size > 3f ? R(0.9f, 1.35f) : R(0.4f, 0.85f);
                    d.Form(0.2f, 0.19f, neck, 0.13f, 0.15f, neck * 0.78f, 0.15f, 0.18f, neck * 0.42f, 0.29f * fat, 0.34f * fat, 0.03f, 0.33f * fat, 0.38f * fat, 0f, 0.27f * fat, 0.3f * fat, 0.02f, 0.12f, 0.13f, 0.08f, 0.06f, 0.06f, 0.2f);
                    Face(One("snout_land", "snout_croon"), eyes, 0.95f, 60f);
                    float leg = size > 3f ? R(0.9f, 1.15f) : R(0.65f, 0.9f);
                    Legs(3.1f, 130f, "foot_hoof", leg, R(1.1f, 1.5f));
                    Legs(5f, 130f, "foot_hoof", leg, R(1.1f, 1.5f), -0.12f);
                    int with = dice.Next(4);
                    if (with == 0) { Top("horn", 0.05f, 0.9f); Top("horn", 0.6f, 0.7f); }
                    if (with == 1) Pair("frill", 0.9f, 80f, 0.9f);
                    if (with == 2) for (int i = 0; i < 4; i++) Top("crest", 1f + i, 0.75f);
                    if (with == 3) { Top("bulb_land", 0.3f, 0.9f); Tail("plume", 0.8f); }
                    break;
                }
                case BeastKind.Way.Hops:
                    d.Form(0.3f, 0.29f, 0.24f, 0.24f, 0.26f, 0.12f, 0.32f * fat, 0.36f * fat, 0f, 0.2f, 0.22f, -0.04f, 0.07f, 0.07f, R(0f, 0.16f));
                    Face(One("beak", "beak_song", "snout_land"), One("eye_blue", "eye_green", "eye_brown"), 1.35f, 52f);
                    Legs(2.2f, 118f, "foot_spring", R(0.5f, 0.72f), 1.5f, 0.22f, 0.18f);
                    if (dice.Next(2) == 0) Pair("frill", 0.6f, 40f, 0.9f); else Pair("wings_small", 1.7f, 70f, 0.8f);
                    Tail(One("plume", "bulb_land"), R(0.7f, 1.1f));
                    break;
                case BeastKind.Way.Strides:
                    d.Form(0.18f, 0.18f, 0.62f, 0.1f, 0.12f, 0.46f, 0.13f, 0.16f, 0.2f, 0.27f * fat, 0.31f * fat, 0f, 0.21f, 0.24f, 0.03f, 0.08f, 0.08f, 0.1f);
                    Face(One("beak", "beak_song"), eyes, 1f, 60f);
                    Legs(3f, 122f, "foot_claw", R(1.15f, 1.55f), R(0.6f, 0.85f), -0.18f, 0.1f);
                    if (dice.Next(2) == 0) Legs(4f, 122f, "foot_claw", R(1.15f, 1.4f), 0.65f, 0.18f, 0.12f);
                    Tail("plume", R(0.9f, 1.4f));
                    if (dice.Next(2) == 0) Top("crest", 0.35f, 0.8f);
                    if (dice.Next(3) == 0) Pair("wings_small", 3f, 70f, 1.1f);
                    break;
                case BeastKind.Way.Trundles:
                    d.Form(0.24f, 0.2f, -0.02f, 0.4f * fat, 0.34f, 0.02f, 0.5f * fat, 0.44f, 0.05f, 0.5f * fat, 0.44f, 0.05f, 0.36f * fat, 0.3f, 0f, 0.14f, 0.13f, -0.03f);
                    Face(One("beak", "snout_land"), One("eye_brown", "eye_green"), 0.9f, 48f);
                    foreach (float s in new[] { 1f, 2.5f, 4f }) Legs(s, 128f, "foot_plain", R(0.38f, 0.5f), 1.6f, 0.05f, 0.16f);
                    for (int i = 0; i < 4; i++) Top("backspikes", 1f + i, R(0.8f, 1.2f));
                    if (dice.Next(2) == 0) Tail("tailclub", 0.9f);
                    if (dice.Next(2) == 0) Top("horn", -0.25f, 1f);
                    break;
                case BeastKind.Way.Crawls:
                    d.Form(0.24f, 0.2f, 0.12f, 0.2f, 0.19f, 0.03f, 0.24f, 0.22f, 0f, 0.25f, 0.23f, 0f, 0.25f, 0.23f, 0f, 0.24f, 0.22f, 0f, 0.21f, 0.19f, 0f, 0.14f, 0.13f, 0.03f, 0.07f, 0.07f, 0.12f);
                    Face(One("beak", "snout_land"), "eye_stalk", 1f, 42f);
                    foreach (float s in new[] { 1.2f, 2.8f, 4.4f, 6f }) Legs(s, 105f, "foot_claw", R(0.42f, 0.6f), 0.7f, 0f, 0.34f);
                    for (int i = 1; i < 7; i += 2) Top(One("bulb_land", "crest"), i, 0.6f);
                    break;
                case BeastKind.Way.Winds:
                    d.Form(0.26f, 0.2f, 0.1f, 0.18f, 0.17f, 0.04f, 0.23f, 0.2f, 0f, 0.25f, 0.22f, 0f, 0.25f, 0.22f, 0f, 0.23f, 0.2f, 0f, 0.19f, 0.17f, 0f, 0.14f, 0.12f, 0f, 0.07f, 0.06f, 0f);
                    Face(One("snout_croon", "maw_howl"), "eye_reptile", 1f, 50f);
                    Pair("frill", 0.8f, 85f, 1.2f);
                    for (int i = 1; i < 7; i++) Top("crest", i, 0.6f);
                    break;
                default:
                    // It swims through the air: broad and flat, with great wings.
                    d.Form(0.24f, 0.18f, 0f, 0.42f * fat, 0.22f, 0f, 0.5f * fat, 0.26f, 0.02f, 0.4f * fat, 0.22f, 0.02f, 0.22f, 0.15f, 0f, 0.12f, 0.09f, 0f, 0.05f, 0.05f, 0f);
                    Face(One("snout_croon", "beak_song"), "eye_blue", 1.1f, 62f);
                    Pair("wings_big", 1.8f, 82f, R(1.2f, 1.7f));
                    Pair("frill", 4.2f, 90f, 0.9f);
                    Tail("plume", 1.2f);
                    if (dice.Next(2) == 0) Top("crest", 1.5f, 1f);
                    break;
            }
            return d;
        }
    }
}

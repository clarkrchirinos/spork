using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// What you have made of one world: how far its air, warmth, water and life have come (0 to 1 each), and your town there.
    [System.Serializable]
    public class Change
    {
        public int key;
        public float air, warmth, water, life;
        /// Which of the four is on its way (-1: none).
        public int doing = -1;
        /// Which piece of its land you came down on, so that it stays the same place when water comes.
        public bool landed;
        public Vector2 landing;
        /// Where the air tree stands, and the middle of the town.
        public Vector2 tree, town;
        /// The animals that came along (their numbers in the book of finds).
        public List<int> guests = new List<int>();
        /// The houses of your town (0: there is none), and how long until the next one stands (seconds).
        public int houses;
        public float grows;
        /// The guns the town has (0 to Raids.MostGuns).
        public int guns;

        public float this[Waking.Step s]
        {
            get => s switch { Waking.Step.Air => air, Waking.Step.Warmth => warmth, Waking.Step.Water => water, _ => life };
            set { switch (s) { case Waking.Step.Air: air = value; break; case Waking.Step.Warmth: warmth = value; break; case Waking.Step.Water: water = value; break; default: life = value; break; } }
        }
        public bool Whole => key >= 0 && key < Stars.Many * 8 && doing >= -1 && doing < 4;
    }

    /// Making a planet livable: what it needs, what that costs, and what it looks like afterward. All else goes by the planet's plan, so a world that
    /// has changed is right everywhere at once: from space, on foot, on the map and in the book.
    public static class Waking
    {
        public enum Step { Air, Warmth, Water, Life }
        /// How long each takes (seconds of play), and what it costs.
        public static readonly float[] Takes = { 75f, 60f, 90f, 100f };
        public static readonly int[] Prices = { 150, 200, 200, 250 };
        public const int MostGuests = 3;

        /// Colder or hotter than this is too much.
        const float Cold = 0.28f, Hot = 0.8f;
        /// Somebody else's world is not yours to change; and where there is no ground, nothing grows.
        public static bool Can(PlanetPlan p) => !p.home && p.people < 0 && p.kind != PlanetKind.Storm;
        /// Has it had this always?
        public static bool Had(PlanetPlan p, Step s)
        {
            p = p.born ?? p;
            return s switch { Step.Air => p.air >= 0.5f, Step.Warmth => p.warmth >= Cold && p.warmth <= Hot, Step.Water => p.water >= 0.4f, _ => p.life >= 0.5f };
        }
        /// Too hot (a shade sail), or too cold (a sun mirror).
        public static bool TooHot(PlanetPlan p) => (p.born ?? p).warmth > Hot;
        public static float Of(PlanetPlan p, Change c, Step s) => Had(p, s) ? 1f : c != null ? c[s] : 0f;
        /// What it needs next (null: nothing any more).
        public static Step? Next(PlanetPlan p, Change c)
        {
            for (int i = 0; i < 4; i++) if (Of(p, c, (Step)i) < 1f) return (Step)i;
            return null;
        }
        public static int Missing(PlanetPlan p, Change c) { int n = 0; for (int i = 0; i < 4; i++) if (Of(p, c, (Step)i) < 1f) n++; return n; }
        public static bool Awake(PlanetPlan p, Change c) => Can(p) && Next(p, c) == null;

        public static string Name(Step s) => s switch { Step.Air => "Air", Step.Warmth => "Warmth", Step.Water => "Water", _ => "Life" };
        /// What one does for it.
        public static string Do(PlanetPlan p, Step s) => s switch { Step.Air => "Plant an air tree", Step.Warmth => TooHot(p) ? "Set up a shade sail" : "Set up a sun mirror", Step.Water => "Bring down an ice rock", _ => "Sow seeds" };
        public static string Meanwhile(PlanetPlan p, Step s) => s switch
        {
            Step.Air => "The air tree grows. The sky takes on color.", Step.Warmth => TooHot(p) ? "The shade sail opens. The ground cools." : "The sun mirror turns to the light. It gets warmer.",
            Step.Water => "An ice rock is on its way. Look up!", _ => "The seeds sprout. The land gets its colors.",
        };
        public static string Then(PlanetPlan p, Step s) => s switch
        {
            Step.Air => $"<b>{p.name}</b> has air now. Nobody needs a helmet there.", Step.Warmth => TooHot(p) ? $"It is pleasantly cool on <b>{p.name}</b> now." : $"It is warm on <b>{p.name}</b> now.",
            Step.Water => $"<b>{p.name}</b> has lakes now.", _ => $"<b>{p.name}</b> lives.",
        };

        // ---------- What it looks like ----------

        /// The planet as it is now, after all that was done to it. (c null: nothing.)
        public static void Apply(PlanetPlan p, Change c, Stars stars)
        {
            if (p.born == null) { if (c == null) return; p.born = p.Copy(); }
            var b = p.born;
            p.Take(b);
            p.stamp++;
            if (c == null) return;
            var dice = new System.Random(p.Key * 503 + (int)(b.seed.x * 100f) + 11);
            float R(float a, float z) => Mathf.Lerp(a, z, (float)dice.NextDouble());
            float K(Step s) => Mathf.SmoothStep(0f, 1f, Had(p, s) ? 0f : c[s]);
            static Color Mix(Color a, Color z, float k) { var o = Color.Lerp(a, z, k); o.a = a.a; return o; }
            Color.RGBToHSV(b.sky, out float skyHue, out float skyRich, out _);
            // (What has hardly any color of its own gets one.)
            float own = R(0f, 1f), cloud = R(0.3f, 0.5f), wet = R(0.34f, 0.46f), seaHue = Mathf.Repeat(0.53f + R(-0.06f, 0.1f), 1f);
            float[] greens = { 0.27f, 0.34f, 0.42f, 0.2f, 0.88f, 0.75f, 0.1f, 0.5f, 0.31f };
            float leaf = greens[dice.Next(greens.Length)] + R(-0.02f, 0.02f);
            if (skyRich < 0.22f) skyHue = 0.5f + own * 0.35f;

            // Air: the sky takes on color, and clouds come.
            float k = K(Step.Air);
            var sky = Color.HSVToRGB(skyHue, Mathf.Clamp(skyRich, 0.4f, 0.55f), 1f);
            p.air = Mathf.Lerp(b.air, Mathf.Max(b.air, 0.88f), k);
            p.sky = Color.Lerp(b.sky, sky, k * 0.8f);
            p.sky.a = p.air;
            float drops = Mathf.Max(b.water, K(Step.Water));
            if (k > 0f || K(Step.Water) > 0f)
            {
                p.cloud = Color.Lerp(b.cloud, Color.Lerp(Color.white, sky, 0.08f), 0.75f * Mathf.Max(k, K(Step.Water)));
                p.cloud.a = Mathf.Max(b.cloud.a, cloud * (0.35f * k + 0.65f * drops * Mathf.Clamp01(p.air * 1.2f)));
            }
            // Warmth: ice goes back to the ends of the world, or fire goes out in the cracks.
            k = K(Step.Warmth);
            p.warmth = Mathf.Lerp(b.warmth, 0.5f, k);
            p.caps = Mathf.Lerp(b.caps, Mathf.Min(b.caps, 0.12f), k);
            p.glow.a = b.glow.a * (1f - 0.9f * k);
            if (k > 0f)
            {
                Color.RGBToHSV(b.mid, out float h, out float s, out _);
                bool hot = TooHot(p);
                (p.low, p.mid, p.high) = (Mix(p.low, Color.HSVToRGB(h, Mathf.Clamp(s, 0.25f, 0.5f), 0.26f), k * 0.6f), Mix(p.mid, Color.HSVToRGB(h, Mathf.Clamp(s, 0.22f, 0.42f), hot ? 0.5f : 0.56f), k * 0.65f), Mix(p.high, Color.HSVToRGB(h, 0.16f, 0.82f), k * 0.4f));
            }
            // Water: the seas fill.
            k = K(Step.Water);
            p.water = Mathf.Lerp(b.water, 0.65f, k);
            if (k > 0f)
            {
                var sea = b.sea.a > 0.05f ? b.sea : Color.HSVToRGB(seaHue, 0.85f, 0.4f);
                sea.a = Mathf.Lerp(b.sea.a, Mathf.Max(b.sea.a, wet), k);
                p.sea = sea;
            }
            // Life: green, or whatever is green there.
            k = K(Step.Life);
            p.life = Mathf.Lerp(b.life, 0.9f, k);
            p.green = k;
            if (k > 0f)
            {
                p.low = Mix(p.low, Color.HSVToRGB(Mathf.Repeat(leaf + 0.03f, 1f), 0.66f, 0.42f), k * 0.85f);
                p.mid = Mix(p.mid, Color.HSVToRGB(Mathf.Repeat(leaf, 1f), 0.62f, 0.64f), k * 0.94f);
                p.high = Mix(p.high, Color.HSVToRGB(Mathf.Repeat(leaf - 0.05f, 1f), 0.42f, 0.86f), k * 0.75f);
            }
            // Rain and leaves wash the air: the sky gets clear and fresh, and with it the light and the water.
            float clear = 0.45f * K(Step.Water) + 0.4f * k;
            if (clear > 0f)
            {
                var clean = Color.HSVToRGB(Mathf.Lerp(0.49f, 0.62f, own), 0.5f, 1f);
                p.sky = Mix(p.sky, clean, clear);
                p.cloud = Mix(p.cloud, Color.Lerp(Color.white, clean, 0.06f), clear);
                p.sea = Mix(p.sea, Color.HSVToRGB(seaHue, 0.8f, 0.46f), clear * 0.6f);
            }
            p.guests = c.life >= 1f && stars != null ? Guests(p, c, stars) : null;
            (p.houses, p.guns, p.townAt) = (c.houses, c.guns, c.town);
            p.sail = Had(p, Step.Warmth) ? 0f : c.warmth;
            p.treeAt = c.air > 0f && !Had(p, Step.Air) ? c.tree : (Vector2?)null;
            p.landing = c.landed ? c.landing : (Vector2?)null;
        }

        /// Which of the animals you have scanned come along: small and peaceful ones, those you found last.
        public static List<int> Choose(PlanetPlan p, SpaceSave s, Stars stars)
        {
            var all = new List<int>();
            int room = Mathf.Min(MostGuests, 4 - BeastKinds.Native(p).Count);
            for (int i = s.finds.Count - 1; i >= 0 && all.Count < room; i--)
            {
                int find = s.finds[i], n = find % 16, key = find / 16;
                if (n >= 4 || key == p.Key) continue;
                var k = Kind(find, stars);
                if (k != null && !k.Giant && !k.fierce && !all.Exists(f => Kind(f, stars).name == k.name)) all.Add(find);
            }
            return all;
        }
        static BeastKind Kind(int find, Stars stars)
        {
            int key = find / 16, star = key / 8;
            if (star < 0 || star >= Stars.Many) return null;
            var from = stars.Open(star).planets.Find(q => q.Key == key);
            if (from == null) return null;
            var all = BeastKinds.Native(from);
            return find % 16 < all.Count ? all[find % 16] : null;
        }
        static List<BeastKind> Guests(PlanetPlan p, Change c, Stars stars)
        {
            var all = new List<BeastKind>();
            int n = BeastKinds.Native(p).Count;
            foreach (int find in c.guests)
                if (n < 4 && Kind(find, stars) is BeastKind k) all.Add(new BeastKind { design = k.design, name = k.name, way = k.way, size = k.size, many = k.many, fierce = k.fierce, number = n++ });
            return all;
        }

        // ---------- The things for it ----------

        /// The air tree, 11 meters high when it is grown: a slender stem with three soft crowns that glow a little.
        public static Mesh Tree => MeshKit.CachedMesh("air tree", () =>
        {
            var w = new Works();
            Color bark = new Color(0.72f, 0.68f, 0.82f), leaf = new Color(0.36f, 0.82f, 0.7f), pale = new Color(0.72f, 1f, 0.9f);
            Vector3 On(float t) => new Vector3(0.55f * Mathf.Sin(t * 2.6f), t * 8.6f, 0.4f * Mathf.Sin(t * 3.4f + 1f) - 0.34f);
            w.Of(Craft.Kind.Painted, bark);
            for (int i = 0; i < 10; i++) w.Rod(On(i / 10f), On((i + 1.15f) / 10f), Mathf.Lerp(0.42f, 0.13f, i / 10f), Mathf.Lerp(0.42f, 0.13f, (i + 1f) / 10f), 14);
            for (int i = 0; i < 5; i++) { float a = i * 1.2566f; w.Rod(new Vector3(0f, 0.5f, 0f), new Vector3(Mathf.Cos(a) * 1.3f, -0.25f, Mathf.Sin(a) * 1.3f), 0.24f, 0.07f, 10); }
            // Each crown is a heap of soft balls, darker below, with little lights among them; a branch leads to each of the lower ones.
            var dice = new System.Random(8);
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            foreach (var (t, r, side) in new[] { (0.5f, 1.15f, 1.5f), (0.72f, 1.45f, -1.5f), (1f, 2.1f, 0f) })
            {
                var stem = On(t);
                var at = stem + new Vector3(side, r * 0.35f, side * 0.4f);
                if (side != 0f) { w.Of(Craft.Kind.Painted, bark); w.Rod(On(t - 0.1f), at - Vector3.up * r * 0.3f, 0.17f, 0.09f, 10); }
                w.Of(Craft.Kind.Painted, leaf * 0.82f);
                w.Ball(at, new Vector3(r * 0.86f, r * 0.62f, r * 0.86f), 26, 16);
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 2.4f + t * 5f, up = i / 9f, wide = r * 0.62f * Mathf.Sqrt(1f - up * up * 0.8f), b = r * R(0.4f, 0.54f);
                    w.Of(Craft.Kind.Painted, Color.Lerp(leaf * 0.88f, new Color(0.62f, 0.95f, 0.72f), up));
                    w.Ball(at + new Vector3(Mathf.Cos(a) * wide, (up - 0.2f) * r * 0.75f, Mathf.Sin(a) * wide), new Vector3(b, b * 0.86f, b), 20, 13);
                }
                w.Of(Craft.Kind.Crystal, pale, true);
                for (int i = 0; i < 8; i++) { float a = i * 0.785f + t * 5f; w.Ball(at + new Vector3(Mathf.Cos(a) * r * 1.02f, r * R(-0.32f, 0.1f), Mathf.Sin(a) * r * 1.02f), Vector3.one * r * 0.075f, 10, 7); }
            }
            return w.Build("air tree");
        });

        /// The sun mirror (gold) or the shade sail (deep blue): six sides, 1 across, looking up.
        public static Mesh Sail(bool shade) => MeshKit.CachedMesh("sail " + shade, () =>
        {
            var w = new Works();
            Color face = shade ? new Color(0.2f, 0.22f, 0.5f) : new Color(1f, 0.86f, 0.5f), rib = shade ? new Color(0.95f, 0.75f, 0.35f) : new Color(0.62f, 0.6f, 0.68f);
            Vector3 At(int i, float r) => new Vector3(Mathf.Cos(i * 1.0472f) * r, 0f, Mathf.Sin(i * 1.0472f) * r);
            for (int i = 0; i < 6; i++)
            {
                // Seven smaller ones side by side, with gaps between.
                w.Of(shade ? Craft.Kind.Painted : Craft.Kind.Iron, face * (i % 2 == 0 ? 1f : 0.9f));
                var m = Quaternion.Euler(0f, 30f, 0f) * At(i, 0.63f);
                w.Round(m, 6, (-0.012f, 0f), (-0.012f, 0.35f), (0.012f, 0.35f), (0.012f, 0f));
                w.Of(Craft.Kind.Iron, rib);
                w.Rod(Vector3.down * 0.04f, m * 1.5f + Vector3.down * 0.03f, 0.022f, 0.012f, 8);
            }
            w.Of(shade ? Craft.Kind.Painted : Craft.Kind.Iron, face);
            w.Round(Vector3.zero, 6, (-0.012f, 0f), (-0.012f, 0.35f), (0.012f, 0.35f), (0.012f, 0f));
            w.Of(Craft.Kind.Iron, rib);
            w.Ball(Vector3.down * 0.09f, new Vector3(0.1f, 0.13f, 0.1f), 16, 10);
            return w.Build("sail");
        });
    }

    /// Your worlds, wherever you are meanwhile: what was begun goes on, towns grow and pay, and what lies in view changes before your eyes.
    public class Worlds
    {
        /// The first houses of a town, the most, what it costs, how long the next house takes, and how long one house takes to pay a shell (seconds).
        public const int First = 5, Full = 30, MostTowns = 30, TownPrice = 400;
        public const float GrowsIn = 40f, PaysIn = 20f;

        readonly SpaceStageGame game;
        float fresh;
        public Worlds(SpaceStageGame g) => game = g;
        SpaceSave S => game.space;

        /// The game begins: every world as you left it (and none as another game left it).
        public void Begin()
        {
            foreach (var s in game.stars.all) foreach (var p in s.planets) if (p.born != null) Waking.Apply(p, null, game.stars);
            foreach (var c in S.changed) if (Plan(c.key) is PlanetPlan p) Apply(p);
            S.changed.RemoveAll(c => Plan(c.key) == null);
        }

        People mine;
        /// Your own people, as those of a town.
        public People Mine
        {
            get
            {
                var style = (CivStyles.Style)(S.seed % CivStyles.Count < 0 ? 0 : S.seed % CivStyles.Count);
                return mine ??= new People { number = -1, name = "your people", body = game.data.creature, colour = SpaceSave.ColourOf(game.data), plan = new PeopleDesign { name = "your people", body = game.data.creature, greet = Greet.Hop, style = style, tall = 0f } };
            }
        }

        public Change Of(PlanetPlan p) => S.changed.Find(c => c.key == p.Key);
        public PlanetPlan Plan(int key) => game.stars.Open(key / 8).planets.Find(p => p.Key == key);
        public IEnumerable<Change> Towns => S.changed.Where(c => c.houses > 0);
        public bool Awake(PlanetPlan p) => Waking.Awake(p, Of(p));

        Change Begun(PlanetPlan p)
        {
            var c = Of(p);
            if (c == null) S.changed.Add(c = new Change { key = p.Key });
            if (!c.landed && game.visit != null && game.visit.plan == p && game.visit.site != null) (c.landed, c.landing) = (true, game.visit.site.land.Shift);
            return c;
        }
        public void Apply(PlanetPlan p) => Waking.Apply(p, Of(p), game.stars);

        /// What can be done now on the world you stand on: the next thing it needs (null: nothing, or something is under way).
        public Waking.Step? Can(PlanetPlan p) { var c = Of(p); return !Waking.Can(p) || c != null && c.doing >= 0 ? null : Waking.Next(p, c); }

        /// Pays for the next thing it needs, and begins it.
        public bool Begin(PlanetPlan p)
        {
            if (!(Can(p) is Waking.Step s) || S.shells < Waking.Prices[(int)s]) return false;
            var c = Begun(p);
            S.shells -= Waking.Prices[(int)s];
            (c.doing, c[s]) = ((int)s, 0.001f);
            if (s == Waking.Step.Air) game.sounds.Once("Tree");
            if (s == Waking.Step.Warmth) game.sounds.Once("Mirror");
            var v = game.visit;
            if (s == Waking.Step.Air && v != null && v.site != null) c.tree = v.FreeSpot(5.5f);
            if (s == Waking.Step.Life) c.guests = Waking.Choose(p, S, game.stars);
            game.hud.events.Add(Waking.Meanwhile(p, s), 9f);
            Apply(p);
            game.Keep();
            return true;
        }

        /// A town, where you stand. False when that can't be.
        public bool Build(PlanetPlan p)
        {
            var v = game.visit;
            if (v == null || v.plan != p || v.part != Visit.Part.Walk || !Awake(p) || p.houses > 0 || S.shells < TownPrice || Towns.Count() >= MostTowns) return false;
            var c = Begun(p);
            S.shells -= TownPrice;
            var at = new Vector2(v.player.transform.position.x, v.player.transform.position.z);
            // (Not on top of the ship, and not at the end of the land.)
            c.town = (at.sqrMagnitude < 1f ? Vector2.down : at.normalized) * Mathf.Clamp(at.magnitude, Village.OwnFar, Village.OwnFar + 50f);
            (c.houses, c.grows) = (First, GrowsIn);
            Apply(p);
            game.hud.events.Add($"Your people land on <b>{p.name}</b>, and build your town.", 10f);
            game.hud.Settled();
            v.Renew();
            game.Keep();
            return true;
        }

        public void Step(float dt)
        {
            bool now = (fresh -= dt) <= 0f;
            if (now) fresh = 0.35f;
            foreach (var c in S.changed)
            {
                bool here = c.key / 8 == game.system.star.id;
                if (c.doing >= 0)
                {
                    var s = (Waking.Step)c.doing;
                    c[s] = Mathf.Min(1f, c[s] + dt / Waking.Takes[c.doing]);
                    if (c[s] >= 1f) { Done(c, s); continue; }
                    if (here && now) Show(Plan(c.key));
                }
                // (Under the felt nobody works.)
                if (c.houses <= 0 || game.smother != null && game.smother.Of(c.key) is Hold h && h.Size >= (int)Smother.Grown.Blanket) continue;
                S.shells += c.houses * dt / PaysIn;
                if (c.houses >= Full || (c.grows -= dt) > 0f) continue;
                c.grows = GrowsIn;
                c.houses++;
                // The town buys its own guns.
                if (c.guns < Raids.GunsAt(c.houses)) { c.guns++; game.hud.events.Add($"Your town on <b>{S.NameOf(Plan(c.key))}</b> has bought {(c.guns == 1 ? "a gun" : "another gun")} against pirates.", 8f); }
                if (here) { Show(Plan(c.key)); if (game.visit != null && game.visit.plan.Key == c.key) game.visit.explore?.town?.Grow(c.houses); }
            }
        }

        /// You buy the town its next gun. False when that can't be.
        public bool Arm(PlanetPlan p)
        {
            var c = Of(p);
            if (c == null || c.houses <= 0 || c.guns >= Raids.MostGuns || S.shells < Raids.PriceOf(c.guns)) return false;
            S.shells -= Raids.PriceOf(c.guns++);
            p.guns = c.guns;
            game.hud.events.Add($"Your town on <b>{p.name}</b> has a new gun, at the way in.", 8f);
            game.Keep();
            return true;
        }

        /// Houses have fallen: everything is as it is now.
        public void Fell(PlanetPlan p) { Show(p); if (game.visit != null && game.visit.plan.Key == p.Key) game.visit.Renew(); }

        /// Its globe is drawn as it is now.
        void Show(PlanetPlan p) { Apply(p); if (p.star == game.system.star.id) game.system.Of(p).Paint(); }

        void Done(Change c, Waking.Step s)
        {
            c.doing = -1;
            var p = Plan(c.key);
            Show(p);
            bool awake = Waking.Awake(p, c);
            // (The animals you brought are known already.)
            if (s == Waking.Step.Life && p.guests != null) foreach (var k in p.guests) if (!S.finds.Contains(Finds.Key(p, k.number))) S.finds.Add(Finds.Key(p, k.number));
            string and = s != Waking.Step.Life ? "" : p.guests != null && p.guests.Count > 0 ? $" Animals you know came along: {string.Join(", ", p.guests.Select(k => k.name.ToLower()))}." : " Scan animals elsewhere, and they come along next time.";
            game.hud.events.Add(Waking.Then(p, s) + and + (awake ? " You can build a town there: press <b>T</b>." : ""), 12f);
            if (awake) { if (!S.woken.Contains(c.key)) S.woken.Add(c.key); game.hud.Woke(); }
            var v = game.visit;
            if (v != null && v.plan == p && s >= Waking.Step.Water) v.Renew();
            game.Keep();
        }

        // ---------- What one sees from space ----------

        /// The ice rock on its way down, and a glint on each mirror.
        public void Draw(Glow glow)
        {
            var ship = game.flight.at;
            foreach (var c in S.changed)
            {
                if (c.key / 8 != game.system.star.id) continue;
                var p = Plan(c.key);
                float t = c.water * Waking.Takes[2];
                if (c.doing == (int)Waking.Step.Water && t < Falls + 5f)
                {
                    var side = (Quaternion.Euler(20f, c.key * 47f, 0f) * -p.at.normalized + Vector3.up * 0.4f).normalized;
                    var foot = p.at + side * p.radius - ship;
                    if (t < Falls)
                    {
                        float k = t / Falls;
                        var at = foot + (side + Vector3.right * 0.7f).normalized * p.radius * 2.6f * (1f - k * k);
                        var back = (side + Vector3.right * 0.7f).normalized;
                        glow.Orb(at, p.radius * 0.05f, new Color(0.8f, 0.95f, 1f));
                        glow.Beam(at + back * p.radius * (0.15f + 0.6f * k), at, p.radius * 0.03f, Color.black, new Color(0.45f, 0.75f, 1f));
                    }
                    else { float k = (t - Falls) / 5f, o = 1f - k; glow.Orb(foot, p.radius * (0.12f + 0.3f * k), new Color(0.9f, 0.97f, 1f) * o * o); glow.Ring(foot, side, p.radius * 0.55f * Mathf.Sqrt(k), p.radius * 0.02f * o, new Color(0.6f, 0.85f, 1f) * o, 48); }
                }
                if (!Waking.Had(p, Waking.Step.Warmth) && c.warmth > 0f && !Waking.TooHot(p))
                    glow.Star(game.system.Of(p).SailAt, p.radius * (0.16f + 0.03f * Mathf.Sin(Time.time * 1.3f)) * Mathf.SmoothStep(0f, 1f, c.warmth * 2f), new Color(1f, 0.85f, 0.5f));
            }
        }
        /// How long the ice rock falls (seconds).
        public const float Falls = 7f;
    }
}

using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// What can be put on the thinking stone.
    public enum Thing { Fruit, Meat, Wood, Stone, Shell, Fire }

    /// The 15 ideas, which two things lead to each, and what they do.
    public static class Ideas
    {
        public class Info
        {
            public Idea idea;
            public Thing a, b;
            /// What it does, and a hint for while it isn't found.
            public string does, hint;
            /// It only gets a use with a later piece of the stage (the fights, and your own rafts).
            public bool later;
        }

        /// What lies on the stone costs this many each (fire is free).
        public const int Cost = 2;
        public const int Count = 15;

        static Info I(Idea idea, Thing a, Thing b, string does, string hint, bool later = false) => new Info { idea = idea, a = a, b = b, does = does, hint = hint, later = later };

        public static readonly Info[] All =
        {
            I(Idea.Cooking, Thing.Meat, Thing.Fire, "Meat feeds twice as much.", "Dinner could be so much better."),
            I(Idea.Baskets, Thing.Fruit, Thing.Wood, "Everyone carries twice as much.", "Something to carry more with."),
            I(Idea.Fishing, Thing.Wood, Thing.Shell, "Gatherers also fish from the shore.", "There is food in the water too."),
            I(Idea.Garden, Thing.Fruit, Thing.Fruit, "You can build gardens, where food grows.", "What if fruit grew next to the huts?"),
            I(Idea.Spears, Thing.Wood, Thing.Stone, "Hunters need fewer hits.", "Something long with a sharp end."),
            I(Idea.Slings, Thing.Meat, Thing.Stone, "Hunters hit from far away.", "Hitting without getting close."),
            I(Idea.Shields, Thing.Stone, Thing.Shell, "Guards will be harder to hurt.", "Something hard to hide behind.", true),
            I(Idea.Wall, Thing.Stone, Thing.Fire, "You will be able to wall in your village.", "Nobody would just walk in any more.", true),
            I(Idea.Drums, Thing.Meat, Thing.Wood, "Your war cry will last longer.", "Boom! Boom! Boom!", true),
            I(Idea.FacePaint, Thing.Fruit, Thing.Shell, "Your tribe wears its own colours.", "Everyone would know who you are."),
            I(Idea.FireDance, Thing.Shell, Thing.Fire, "They dance round the fire at night.", "Nights by the fire are a bit quiet."),
            I(Idea.Gifts, Thing.Shell, Thing.Shell, "You can send a gift of shells to other tribes.", "Something pretty for somebody else."),
            I(Idea.Paths, Thing.Stone, Thing.Stone, "Walking near the village is faster.", "It is so bumpy round the village."),
            I(Idea.Bridge, Thing.Wood, Thing.Wood, "You can build a bridge over the lake.", "The long way round the lake takes ages."),
            I(Idea.Rafts, Thing.Wood, Thing.Fire, "A raft in your tribe's colour lies at the beach. One day you will sail it.", "What is out there on the sea?", true),
        };

        static readonly (Thing a, Thing b, string words)[] Silly =
        {
            (Thing.Fruit, Thing.Meat, "It tastes of fruit. And of meat. Nobody wants any more."),
            (Thing.Fruit, Thing.Stone, "The stone is sticky now. So is everybody else."),
            (Thing.Fruit, Thing.Fire, "Pop! Hot fruit, all over the village."),
            (Thing.Meat, Thing.Meat, "Meat on meat makes... more meat."),
            (Thing.Meat, Thing.Shell, "It looked like a fish for a moment. It was not a fish."),
            (Thing.Fire, Thing.Fire, "More fire! Something smells a little burnt."),
        };

        static bool Same(Thing a, Thing b, Thing x, Thing y) => a == x && b == y || a == y && b == x;

        public static Info Of(Idea idea) => System.Array.Find(All, i => i.idea == idea);
        public static string Name(Idea idea) => TribeLibrary.IdeaName((int)idea);
        public static string Name(Thing t) => t.ToString().ToLowerInvariant();

        /// The idea two things lead to (in either order), or None for a silly pair.
        public static Idea From(Thing a, Thing b) => System.Array.Find(All, i => Same(i.a, i.b, a, b))?.idea ?? Idea.None;

        /// What happens with a silly pair.
        public static string Joke(Thing a, Thing b) => System.Array.Find(Silly, s => Same(s.a, s.b, a, b)).words;

        /// What it costs to put these on the stone. (Fruit and meat are both food.)
        public static (Good, int)[] Price(Thing a, Thing b) =>
            new[] { a, b }.Where(t => t != Thing.Fire).GroupBy(GoodOf).Select(g => (g.Key, g.Count() * Cost)).ToArray();

        public static Good GoodOf(Thing t) => t switch { Thing.Wood => Good.Wood, Thing.Stone => Good.Stone, Thing.Shell => Good.Shell, _ => Good.Food };

        public static string Words((Good good, int much)[] price) => price.Length == 0 ? "Free" : string.Join(", ", price.Select(p => p.much + " " + p.good.ToString().ToLowerInvariant() + (p.good == Good.Shell ? "s" : "")));
    }

    /// The thinking stone, once it is built (before that nobody can think of anything): two things are laid on it, somebody tinkers with them for a while, and it turns out to be
    /// an idea or a silly mess. Remembers what was found and which pairs were no good.
    public class ThinkingStone : MonoBehaviour
    {
        /// Radius: of the whole building. Top: how high up the two hollows are that things are laid in.
        public const float TinkerTime = 20f, Radius = 2.1f, Top = 1.13f;
        public bool Built => site != null;

        public readonly HashSet<Idea> found = new HashSet<Idea>();
        /// The silly pairs that were tried (the lower thing first).
        public readonly HashSet<(Thing, Thing)> tried = new HashSet<(Thing, Thing)>();
        /// What lies on it now, if somebody is to tinker, and how far that is (0..1).
        public (Thing a, Thing b)? lying;
        public float progress;
        public Vector3 at;
        public Worksite site;

        TribeStageGame game;
        Transform things;
        float clock, nextLook;

        class Bit { public Transform t; public Vector3 speed; public float age, lasts, size; }
        readonly List<Bit> bits = new List<Bit>();
        public bool Puffing => bits.Count > 0;

        static (Thing, Thing) Pair(Thing a, Thing b) => a <= b ? (a, b) : (b, a);
        public bool Tried(Thing a, Thing b) => tried.Contains(Pair(a, b));
        /// Is it known already what these two give?
        public bool Known(Thing a, Thing b) => Tried(a, b) || found.Contains(Ideas.From(a, b));

        public void Init(TribeStageGame g, Village v)
        {
            game = g;
            transform.SetParent(v.transform, false);
        }

        /// The building is ready: from now on it can be clicked, and tinkered at.
        public void Raised(Building b)
        {
            at = b.at;
            transform.SetPositionAndRotation(at, b.model.rotation);
            b.site = site = new Worksite { work = Work.Think, stone = this, at = at, radius = Radius, middle = at + Vector3.up, size = Radius };
            game.sites.all.Insert(0, site);
        }

        /// A round floor of flat stones with the table in the middle, and a half ring of tall leaning stones behind it, painted
        /// with spirals and with a lamp hanging between them.
        public static void Model(System.Action<string, Color, System.Action<MeshKit.Builder>> piece, Color colour)
        {
            Matrix4x4 Up(float x, float y, float z) => MeshKit.TRS(new Vector3(x, y, z), new Vector3(-90f, 0f, 0f), Vector3.one);
            // The tall stones: how far round, and how tall.
            var tall = new[] { (-62f, 1.9f), (-21f, 2.8f), (21f, 3.05f), (62f, 2.1f) };
            Matrix4x4 Standing(float turn, float high) => Matrix4x4.Rotate(Quaternion.Euler(0f, 180f + turn, 0f)) * MeshKit.TRS(new Vector3(0f, high * 0.45f, 1.68f), new Vector3(-9f, 0f, turn * 0.04f), Vector3.one);
            piece("floor", Color.Lerp(Island.RockColor, Color.white, 0.18f), b =>
            {
                MeshKit.Cone(b, Up(0f, -0.35f, 0f), 14, 2.1f, 0.5f, 2.02f);
                for (int i = 0; i < 9; i++) { float a = (i * 40f + 20f) * Mathf.Deg2Rad; MeshKit.Sphere(b, MeshKit.TRS(new Vector3(Mathf.Cos(a) * 1.55f, 0.16f, Mathf.Sin(a) * 1.55f), new Vector3(0f, i * 40f, 0f), new Vector3(0.5f, 0.07f, 0.42f)), 8, 4, 0.1f, i + 1); }
                MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0f, 2.1f), Vector3.zero, new Vector3(0.75f, 0.12f, 0.4f)), 9, 4, 0.08f, 3);
            });
            piece("rock", new Color(0.52f, 0.5f, 0.66f), b =>
            {
                MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.45f, 0f), Vector3.zero, new Vector3(0.95f, 0.6f, 0.75f)), 11, 7, 0.1f, 5);
                MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0.76f, 0f), new Vector3(-90f, 0f, 0f), new Vector3(1f, 0.82f, 1f)), 11, 0.9f, 0.34f, 1.08f);
                foreach (var (turn, high) in tall) MeshKit.Sphere(b, Standing(turn, high) * Matrix4x4.Scale(new Vector3(0.46f, high * 0.58f, 0.27f)), 8, 7, 0.09f, Mathf.RoundToInt(high * 10f));
            });
            piece("hollows", new Color(0.3f, 0.28f, 0.42f), b =>
            {
                foreach (float x in new[] { -0.48f, 0.48f }) MeshKit.Sphere(b, MeshKit.TRS(new Vector3(x, Top - 0.01f, 0f), Vector3.zero, new Vector3(0.38f, 0.035f, 0.38f)), 14, 4);
            });
            piece("spirals", new Color(1f, 0.78f, 0.25f), b =>
            {
                foreach (var (turn, high) in tall)
                    for (int i = 0; i < 15; i++)
                    {
                        float a = i * 0.62f, r = 0.02f + i * 0.0155f;
                        MeshKit.Sphere(b, Standing(turn, high) * MeshKit.TRS(new Vector3(Mathf.Cos(a) * r, high * 0.2f + Mathf.Sin(a) * r, -0.27f), Vector3.zero, new Vector3(0.036f, 0.036f, 0.05f)), 5, 4);
                    }
                for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; MeshKit.Sphere(b, MeshKit.TRS(new Vector3(Mathf.Cos(a) * 1.05f, 0.95f, Mathf.Sin(a) * 0.86f), Vector3.zero, Vector3.one * 0.06f), 6, 4); }
            });
            piece("ribbons", colour, b =>
            {
                // A rope from top to top, with little flags.
                for (int s = 0; s < tall.Length - 1; s++)
                {
                    Vector3 p = Standing(tall[s].Item1, tall[s].Item2).MultiplyPoint3x4(new Vector3(0f, tall[s].Item2 * 0.4f, 0f)), q = Standing(tall[s + 1].Item1, tall[s + 1].Item2).MultiplyPoint3x4(new Vector3(0f, tall[s + 1].Item2 * 0.4f, 0f));
                    Vector3 On(float t) => Vector3.Lerp(p, q, t) + Vector3.down * Mathf.Sin(t * Mathf.PI) * 0.22f;
                    for (int i = 0; i < 6; i++)
                    {
                        Vector3 u = On(i / 6f), w = On((i + 1) / 6f);
                        MeshKit.Cone(b, Matrix4x4.TRS(u, Quaternion.LookRotation(w - u), Vector3.one), 5, 0.035f, (w - u).magnitude, 0.035f);
                        if (i % 2 == 1) MeshKit.Cone(b, MeshKit.TRS(u, new Vector3(90f, 0f, 0f), new Vector3(1f, 0.3f, 1f)), 4, 0.13f, 0.34f);
                    }
                }
            });
        }

        // ---------- Trying two things ----------

        /// Why these two can't be tried now, or null if they can.
        public string Why(Thing a, Thing b)
        {
            if (!Built) return "Build a thinking stone first.";
            if (lying.HasValue) return "Somebody is still tinkering.";
            if (Tried(a, b)) return "That was no good. Nobody wants to try it again.";
            var idea = Ideas.From(a, b);
            if (found.Contains(idea)) return "You already know what that gives: " + Ideas.Name(idea).ToLowerInvariant() + ".";
            var price = Ideas.Price(a, b);
            return game.home.Has(price) ? null : "You don't have enough: it costs " + Ideas.Words(price) + ".";
        }

        /// Pays for the two things and lays them on the stone.
        public bool Begin(Thing a, Thing b)
        {
            if (Why(a, b) != null || !game.home.Pay(Ideas.Price(a, b))) return false;
            Lay(a, b, 0f);
            return true;
        }

        /// The two things lie on the stone, and somebody has tinkered with them this long already (0..1).
        public void Lay(Thing a, Thing b, float tinkered)
        {
            lying = (a, b);
            progress = tinkered;
            nextLook = 0f;
            things = new GameObject("things").transform;
            things.SetParent(transform, false);
            Lay(a, -0.48f);
            Lay(b, 0.48f);
        }

        void Lay(Thing t, float x)
        {
            var root = new GameObject(t.ToString()).transform;
            root.SetParent(things, false);
            root.localPosition = new Vector3(x, Top, 0f);
            root.localScale = Vector3.one * 0.62f;
            if (t == Thing.Fire)
                Village.Piece(root, "flame", MeshKit.Cached("smallFlame", b =>
                {
                    for (int i = 0; i < 3; i++) MeshKit.Cone(b, MeshKit.TRS(new Vector3(Mathf.Cos(i * 2.1f), 0f, Mathf.Sin(i * 2.1f)) * 0.14f, new Vector3(-90f, i * 40f, 0f), Vector3.one), 6, 0.24f, 0.95f - i * 0.2f);
                }), CellAssets.glow, new Color(1.6f, 0.7f, 0.18f));
            else if (t == Thing.Meat) MeatModel(root);
            else Village.Piece(root, "heap", JobWear.GoodMesh(Ideas.GoodOf(t), 1), CellAssets.part, JobWear.GoodColor(Ideas.GoodOf(t)));
        }

        /// A bit of meat with a bone in it.
        public static void MeatModel(Transform root)
        {
            Village.Piece(root, "meat", MeshKit.Cached("tribeMeat", b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(-0.08f, 0.2f, 0f), Vector3.zero, new Vector3(0.36f, 0.2f, 0.24f)), 9, 6, 0.08f, 3)), CellAssets.part, new Color(0.78f, 0.3f, 0.26f));
            Village.Piece(root, "bone", MeshKit.Cached("tribeBone", b =>
            {
                MeshKit.Cone(b, MeshKit.TRS(new Vector3(0.1f, 0.2f, 0f), new Vector3(0f, 90f, 0f), Vector3.one), 6, 0.06f, 0.42f, 0.05f);
                foreach (float z in new[] { -0.06f, 0.06f }) MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0.53f, 0.2f, z), Vector3.zero, Vector3.one * 0.08f), 6, 4);
            }), CellAssets.part, new Color(0.98f, 0.95f, 0.86f));
        }

        /// Somebody tinkers for a moment. True if that was enough.
        public bool Tinker(float secs, Member who)
        {
            if (!lying.HasValue) return true;
            progress += secs / TinkerTime;
            if (progress < 1f) return false;
            var (a, b) = lying.Value;
            lying = null;
            progress = 0f;
            CellAssets.Kill(things.gameObject);
            var idea = Ideas.From(a, b);
            if (idea != Idea.None)
            {
                found.Add(idea);
                Puff(new Color(1.7f, 1.3f, 0.4f), CellAssets.glow, 22, 3.2f);
                game.home.Learned(idea);
                var info = Ideas.Of(idea);
                game.hud.Toast("Idea: " + Ideas.Name(idea).ToLowerInvariant() + "! " + info.does + (info.later ? " (It has no use yet.)" : ""), 8f);
                game.hud.Think(who, UI.Pictures.Of(idea));
            }
            else
            {
                tried.Add(Pair(a, b));
                Puff(new Color(0.13f, 0.12f, 0.15f), CellAssets.part, 26, 1.6f);
                game.hud.Toast(Ideas.Joke(a, b), 7f);
                game.hud.Think(who, UI.Pictures.Oops);
            }
            return true;
        }

        /// Little balls fly up from the stone: golden for an idea, soot for a silly pair.
        void Puff(Color c, Material mat, int count, float speed)
        {
            var rnd = new System.Random(count);
            float R() => (float)rnd.NextDouble();
            for (int i = 0; i < count; i++)
            {
                var root = new GameObject("puff").transform;
                root.SetParent(transform, false);
                float a = R() * Mathf.PI * 2f, wide = 0.25f + R() * 0.6f;
                root.position = at + Vector3.up * (Top + 0.2f);
                Village.Piece(root, "ball", MeshKit.Cached("tribePuff", b => MeshKit.Sphere(b, Matrix4x4.identity, 7, 5)), mat, c);
                bits.Add(new Bit { t = root, speed = new Vector3(Mathf.Cos(a) * wide, 0.5f + R(), Mathf.Sin(a) * wide) * speed, lasts = 0.9f + R() * 0.8f, size = 0.07f + R() * 0.1f });
            }
        }

        // ---------- Who tinkers ----------

        public void Step(float dt)
        {
            clock += dt;
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                b.age += dt;
                if (b.age >= b.lasts) { CellAssets.Kill(b.t.gameObject); bits.RemoveAt(i); continue; }
                b.speed *= Mathf.Exp(-1.6f * dt);
                b.t.position += b.speed * dt;
                b.t.localScale = Vector3.one * (b.size * Mathf.Sin(Mathf.PI * Mathf.Sqrt(b.age / b.lasts)));
            }
            if (!lying.HasValue || !Built || site.taken != null || clock < nextLook) return;
            nextLook = clock + 0.5f;
            var who = Tinkerer(out var spot);
            if (who != null) who.OrderWork(site, spot);
        }

        /// The nearest free member: rather one without a job (the chief too), never one that carries something or does what you
        /// told it to.
        Member Tinkerer(out Vector3 spot)
        {
            spot = default;
            Member best = null;
            float bestD = float.MaxValue;
            foreach (var m in game.home.members)
            {
                if (m.grown < 1f || m.load > 0 || m.state == Member.State.Ordered && (m.Walking || m.task != Member.Task.None)) continue;
                float d = new Vector2(m.Position.x - at.x, m.Position.z - at.z).magnitude + (m.job != Job.None ? 40f : 0f) + (m.task != Member.Task.None ? 15f : 0f);
                if (d >= bestD || !game.sites.Spot(site, m, out var p)) continue;
                bestD = d;
                best = m;
                spot = p;
            }
            return best;
        }
    }
}

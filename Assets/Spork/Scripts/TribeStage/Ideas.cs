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
            /// It only gets a use once strangers land on the island (a later piece of the stage).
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
            I(Idea.Gifts, Thing.Shell, Thing.Shell, "You will be able to send shells to other tribes.", "Something pretty for somebody else.", true),
            I(Idea.Paths, Thing.Stone, Thing.Stone, "Walking near the village is faster.", "It is so bumpy round the village."),
            I(Idea.Bridge, Thing.Wood, Thing.Wood, "You can build a bridge over the lake.", "The long way round the lake takes ages."),
            I(Idea.Rafts, Thing.Wood, Thing.Fire, "You will be able to sail to other beaches.", "What is out there on the sea?", true),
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

    /// The thinking stone by the fire: two things are laid on it, somebody tinkers with them for a while, and it turns out to be
    /// an idea or a silly mess. Remembers what was found and which pairs were no good.
    public class ThinkingStone : MonoBehaviour
    {
        public const float TinkerTime = 20f, Radius = 1.1f, FromFire = 7f;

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
            // On the side the view starts from, clear of the goods; or wherever there is room.
            at = v.at;
            for (int ring = 0; ring < 4; ring++)
            {
                bool ok = false;
                for (int i = 0; i < 16 && !ok; i++)
                {
                    float a = (-40f + (i + 1) / 2 * (i % 2 == 0 ? 22.5f : -22.5f)) * Mathf.Deg2Rad;
                    at = v.at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (FromFire + ring);
                    at.y = Island.Height(at.x, at.z);
                    ok = !g.island.InObstacle(at, Radius + 1f, out _) && Island.Depth(at.x, at.z) < -0.2f && Island.Normal(at.x, at.z).y > 0.9f && g.finder.Snap(at, 2f, out _);
                }
                if (ok) break;
            }
            transform.SetParent(v.transform, false);
            transform.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, Island.Normal(at.x, at.z)));
            Model();
            site = new Worksite { work = Work.Think, stone = this, at = at, radius = Radius, middle = at + Vector3.up * 0.6f, size = Radius * 1.25f };
            g.sites.all.Insert(0, site);
            g.island.obstacles.Add(new Island.Obstacle { at = new Vector2(at.x, at.z), radius = Radius, top = at.y + 1.2f, foot = at.y, model = transform });
            g.finder.Changed(at, Radius + 2f);
        }

        void Model()
        {
            Village.Piece(transform, "rock", MeshKit.Cached("thinkingRock", b =>
            {
                MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.12f, 0f), Vector3.zero, new Vector3(1.15f, 0.6f, 1.05f)), 11, 7, 0.1f, 5);
                MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0.42f, 0f), new Vector3(-90f, 0f, 0f), Vector3.one), 11, 0.98f, 0.34f, 1.12f);
            }), CellAssets.part, new Color(0.52f, 0.5f, 0.66f));
            Village.Piece(transform, "hollows", MeshKit.Cached("thinkingHollows", b =>
            {
                foreach (float x in new[] { -0.48f, 0.48f }) MeshKit.Sphere(b, MeshKit.TRS(new Vector3(x, 0.76f, 0f), Vector3.zero, new Vector3(0.38f, 0.035f, 0.38f)), 14, 4);
            }), CellAssets.part, new Color(0.3f, 0.28f, 0.42f));
            // Painted dots round the edge.
            Village.Piece(transform, "dots", MeshKit.Cached("thinkingDots", b =>
            {
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 6f;
                    MeshKit.Sphere(b, MeshKit.TRS(new Vector3(Mathf.Cos(a) * 1.06f, 0.61f, Mathf.Sin(a) * 1.06f), Vector3.zero, Vector3.one * 0.065f), 6, 4);
                }
            }), CellAssets.part, new Color(1f, 0.78f, 0.25f));
        }

        // ---------- Trying two things ----------

        /// Why these two can't be tried now, or null if they can.
        public string Why(Thing a, Thing b)
        {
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
            root.localPosition = new Vector3(x, 0.77f, 0f);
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
                game.hud.Toast("Idea: " + Ideas.Name(idea).ToLowerInvariant() + "! " + info.does + (info.later ? " (Once strangers come.)" : ""), 8f);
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
                root.position = at + Vector3.up * 0.9f;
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
            if (!lying.HasValue || site.taken != null || clock < nextLook) return;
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

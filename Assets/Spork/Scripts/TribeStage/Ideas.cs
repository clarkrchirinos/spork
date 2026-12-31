using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// What can be put on the thinking stone.
    public enum Thing { Fruit, Meat, Wood, Stone, Shell, Fire, Hide }

    /// The 15 ideas, which two things lead to each, and what they do. (Tribes that eat only plants or only meat have 14.)
    public static class Ideas
    {
        public class Info
        {
            public Idea idea;
            public Thing a, b;
            /// How the two things make it, what it does, and a hint for while it isn't found.
            public string how, does, hint;
            /// It only gets a use with a later piece of the stage (your own rafts).
            public bool later;
        }

        /// What lies on the stone costs this many each (fire is free).
        public const int Cost = 2;
        public static int Count => All.Length;

        static Info I(Idea idea, Thing a, Thing b, string how, string does, string hint, bool later = false) => new Info { idea = idea, a = a, b = b, how = how, does = does, hint = hint, later = later };

        /// The ideas this tribe can have.
        public static Info[] All => !TribeDiet.Meat ? PlantEaters : !TribeDiet.Plants ? MeatEaters : Anything;

        static readonly Info[] Anything =
        {
            I(Idea.Cooking, Thing.Meat, Thing.Fire, "Meat, roasted over the fire.", "Hunters bring twice as much meat.", "Dinner could be so much better."),
            I(Idea.Baskets, Thing.Fruit, Thing.Wood, "Thin twigs woven into something to put fruit in.", "Everyone carries twice as much.", "Something to carry more fruit with."),
            I(Idea.Fishing, Thing.Wood, Thing.Shell, "A long stick with a hook cut from a shell.", "Fishers catch a fish four times as fast.", "Scooping up fish takes so long. If only we had a hook!"),
            I(Idea.Garden, Thing.Fruit, Thing.Fruit, "Put fruit in the ground and more fruit comes up.", "You can build gardens, where food grows.", "What if fruit grew next to the huts?"),
            I(Idea.Spears, Thing.Wood, Thing.Stone, "A sharp stone on a long stick.", "Everyone hits half as hard again.", "Something long with a sharp end."),
            I(Idea.Slings, Thing.Hide, Thing.Stone, "A strap of hide flings a stone a long way.", "Hunters and guards hit from far away.", "Swing it round and let go!"),
            I(Idea.Shields, Thing.Hide, Thing.Hide, "One thick hide on top of another.", "Guards are harder to hurt, and in a fight you can call: Shields up!", "Something tough to hide behind."),
            I(Idea.Wall, Thing.Stone, Thing.Stone, "Stone upon stone upon stone.", "You can build a wall round your village.", "Nobody would just walk in any more."),
            I(Idea.Drums, Thing.Hide, Thing.Shell, "Hide pulled tight over a big hollow shell.", "Your war cry lasts twice as long.", "Boom! Boom! Boom!"),
            I(Idea.FacePaint, Thing.Fruit, Thing.Shell, "Red juice, mixed in a shell.", "Your tribe wears its own colours.", "Berry juice never comes off. Hmm..."),
            I(Idea.FireDance, Thing.Wood, Thing.Fire, "More wood, a bigger fire, and round it they go.", "They dance round the fire at night, and heal faster there.", "The fire could be bigger. Much bigger!"),
            I(Idea.Gifts, Thing.Shell, Thing.Shell, "Pretty shells, strung together.", "You can send a gift of shells to other tribes.", "Something pretty for somebody else."),
            I(Idea.Paths, Thing.Stone, Thing.Shell, "Flat stones, with crushed shells between them.", "Walking near the village is faster.", "It is so bumpy round the village."),
            I(Idea.Bridge, Thing.Wood, Thing.Wood, "Log after log, all the way across.", "You can build a bridge over the lake.", "The long way round the lake takes ages."),
            I(Idea.Rafts, Thing.Wood, Thing.Hide, "Logs to float on, and a hide for a sail.", "A raft in your tribe's colour lies at the beach. One day you will sail it.", "It floats, but how do we catch the wind?", true),
        };

        /// Without meat they bake their fruit, and nobody thinks of fishing.
        static readonly Info[] PlantEaters = Anything.Where(i => i.idea != Idea.Fishing).Select(i => i.idea == Idea.Cooking
            ? I(Idea.Cooking, Thing.Fruit, Thing.Fire, "Fruit, baked by the fire till it is soft and sweet.", "Gatherers bring twice as much fruit.", "Dinner could be so much better.") : i).ToArray();

        /// Without fruit there is nothing to plant, and the red for their faces comes from a stone.
        static readonly Info[] MeatEaters = Anything.Where(i => i.idea != Idea.Garden).Select(i => i.idea switch
        {
            Idea.Baskets => I(Idea.Baskets, Thing.Meat, Thing.Wood, "Thin twigs woven into something to put meat in.", "Everyone carries twice as much.", "Something to carry more meat with."),
            Idea.FacePaint => I(Idea.FacePaint, Thing.Stone, Thing.Fire, "A red stone, baked in the fire and ground to dust.", "Your tribe wears its own colours.", "That red dust never comes off. Hmm..."),
            _ => i,
        }).ToArray();

        /// What strangers like, among the ideas this tribe can have.
        public static int[] Liked(int[] likes)
        {
            var can = likes.Select(i => Of((Idea)i) != null ? i : (int)((Idea)i == Idea.Garden ? Idea.Fishing : Idea.Garden)).ToArray();
            for (int i = 1; i < can.Length; i++) if (can[i] == can[i - 1]) can[i] = (int)Idea.Drums;
            return can;
        }

        static readonly (Thing a, Thing b, string words)[] Silly =
        {
            (Thing.Wood, Thing.Shell, "A stick with a shell on it. Very pretty. What is it for?"),
            (Thing.Fruit, Thing.Meat, "It tastes of fruit. And of meat. Nobody wants any more."),
            (Thing.Fruit, Thing.Stone, "The stone is sticky now. So is everybody else."),
            (Thing.Fruit, Thing.Fire, "Pop! Hot fruit, all over the village."),
            (Thing.Fruit, Thing.Hide, "A hat full of squashed fruit. It drips."),
            (Thing.Meat, Thing.Meat, "Meat on meat makes... more meat."),
            (Thing.Meat, Thing.Wood, "Now the wood smells of dinner. And dinner is full of splinters."),
            (Thing.Meat, Thing.Stone, "Very flat meat. It won't come off the stone."),
            (Thing.Meat, Thing.Shell, "It looked like a fish for a moment. It was not a fish."),
            (Thing.Meat, Thing.Hide, "That is just the animal again, only sadder."),
            (Thing.Stone, Thing.Fire, "A hot stone. Ow! Ow! Who wants to hold it next?"),
            (Thing.Shell, Thing.Fire, "Crack! Bits of shell everywhere. Mind your feet."),
            (Thing.Fire, Thing.Fire, "More fire! Something smells a little burnt."),
            (Thing.Fire, Thing.Hide, "Phew, what a stink! Everyone moves to the other side of the village."),
        };

        /// The hut an idea belongs in, if it is about gathering, hunting or fishing. (Its thing is kept there, and only helps
        /// once that hut stands.)
        public static BuildingKind? HutOf(Idea idea) => idea switch
        {
            Idea.Baskets => BuildingKind.Gathering, Idea.Garden => BuildingKind.Gathering,
            Idea.Spears => BuildingKind.Hunting, Idea.Slings => BuildingKind.Hunting, Idea.Cooking => TribeDiet.Meat ? BuildingKind.Hunting : BuildingKind.Gathering,
            Idea.Fishing => BuildingKind.Fishing,
            _ => null,
        };

        /// The ideas that belong in a hut.
        public static IEnumerable<Idea> In(BuildingKind hut) => All.Where(i => HutOf(i.idea) == hut).Select(i => i.idea);

        static bool Same(Thing a, Thing b, Thing x, Thing y) => a == x && b == y || a == y && b == x;

        public static Info Of(Idea idea) => System.Array.Find(All, i => i.idea == idea);
        public static string Name(Idea idea) => TribeLibrary.IdeaName((int)idea);
        public static string Name(Thing t) => t.ToString().ToLowerInvariant();

        /// The idea two things lead to (in either order), or None for a silly pair.
        public static Idea From(Thing a, Thing b) => System.Array.Find(All, i => Same(i.a, i.b, a, b))?.idea ?? Idea.None;

        /// What happens with a silly pair.
        public static string Joke(Thing a, Thing b) => System.Array.Find(Silly, s => Same(s.a, s.b, a, b)).words;

        /// What it costs to put these on the stone.
        public static (Good, int)[] Price(Thing a, Thing b) =>
            new[] { a, b }.Where(t => t != Thing.Fire).GroupBy(GoodOf).Select(g => (g.Key, g.Count() * Cost)).ToArray();

        public static Good GoodOf(Thing t) => t switch { Thing.Wood => Good.Wood, Thing.Stone => Good.Stone, Thing.Shell => Good.Shell, Thing.Meat => Good.Meat, Thing.Hide => Good.Hide, _ => Good.Fruit };

        public static string Words((Good good, int much)[] price) => price.Length == 0 ? "Free" : string.Join(", ", price.Select(p => p.much + " " + p.good.ToString().ToLowerInvariant() + (p.good == Good.Shell ? "s" : "")));
    }

    /// The thinking stone, once it is built (before that nobody can think of anything): two things are laid on it, somebody tinkers with them for a while, and it turns out to be
    /// an idea or a silly mess. Remembers what was found and which pairs were no good.
    public class ThinkingStone : MonoBehaviour
    {
        /// Radius: of the whole building. Top: how high up the two hollows are that things are laid in.
        public const float TinkerTime = 20f, Radius = 2.3f, Top = 1.13f;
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
            // (Whoever tinkers stands at the way in, not behind the wall.)
            b.site = site = new Worksite { work = Work.Think, stone = this, at = at, radius = Radius, middle = at + Vector3.up * 1.5f, size = Radius, stand = at + b.model.rotation * Vector3.forward * (Radius + 0.75f) };
            game.sites.all.Insert(0, site);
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
            if (t == Thing.Fire) Firelight.Flames(root).localScale = Vector3.one * 0.55f;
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
                game.hud.Event("Idea: " + Ideas.Name(idea).ToLowerInvariant() + "! " + info.how + " " + info.does + (info.later ? " (It has no use yet.)" : Ideas.HutOf(idea) is BuildingKind hut && !game.home.Stands(hut) ? " Build a " + Buildings.Of(hut).name.ToLowerInvariant() + " for it!" : ""), 8f);
                game.hud.Think(who, UI.Pictures.Of(idea));
            }
            else
            {
                tried.Add(Pair(a, b));
                Puff(new Color(0.13f, 0.12f, 0.15f), CellAssets.part, 26, 1.6f);
                game.hud.Event(Ideas.Joke(a, b), 7f);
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

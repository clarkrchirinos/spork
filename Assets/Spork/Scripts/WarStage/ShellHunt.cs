using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// The shells of an island: little groups of them on the beach, all the way round (walk over one to pick it up; after a while the
    /// sea brings another), and a basket full in every camp. Towns that want peace take them for their trust (see TownTrust).
    public class ShellHunt
    {
        public const int Groups = 34, NearBoat = 3;
        /// So near you pick one up; from so far you see them; so long it takes until another lies there, when you are that far away.
        public const float Reach = 1.15f, SeenFrom = 70f, BackAfter = 110f, BackFrom = 32f, BasketReach = 2.1f, FlyFor = 0.28f;
        /// What is in the baskets of the camps at home, and over the sea.
        static readonly int[] AtHome = { 8, 10, 12 };
        const int OverSea = 14;
        /// What you bring along from your village's store.
        public const int MostFromHome = 15;

        public class Shell
        {
            public Transform thing;
            public Vector3 at;
            public Quaternion turn;
            public float size, glint;
            /// Since you picked it up (below 0: it lies there).
            public float gone = -1f, back;
            public bool Lies => gone < 0f;
        }

        public readonly List<Shell> all = new List<Shell>();
        readonly WarStageGame game;
        readonly Camps camps;
        readonly Transform root;
        // (Its own dice, so that the rest of the game rolls the same numbers with or without it.)
        readonly System.Random dice;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        float R(float a, float b) => a + (float)dice.NextDouble() * (b - a);

        WarSave War => game.data.war;
        public int Have => War.shells;

        public ShellHunt(Camps c)
        {
            camps = c;
            game = c.game;
            dice = new System.Random(unchecked(Island.Map * 17 + 3));
            root = new GameObject("shells").transform;
            root.SetParent(game.transform, false);
            Scatter();
            Purse();
        }

        /// The first time: some of what your village had in its store.
        void Purse()
        {
            if (War.purse) return;
            War.purse = true;
            var goods = game.data.tribe?.goods;
            if (goods != null && goods.Length > (int)Good.Shell) War.shells += Mathf.Min(MostFromHome, goods[(int)Good.Shell]);
        }

        // ---------- One shell ----------

        public static readonly (Color all, Color bands)[] Colours =
        {
            (new Color(1f, 0.94f, 0.84f), new Color(0.95f, 0.62f, 0.42f)), (new Color(1f, 0.72f, 0.66f), new Color(0.88f, 0.38f, 0.4f)), (new Color(0.88f, 0.8f, 1f), new Color(0.6f, 0.44f, 0.84f)),
        };

        /// A ribbed fan with a hump and a wavy edge, made to be seen from close by. (across, and from the hinge to the edge)
        static Vector3 Rib(float u, float v, float over)
        {
            float a = (u - 0.5f) * 2.6f, wave = Mathf.Cos(u * 9f * StrangerHuts.Whole), aside = Mathf.Abs(u - 0.5f) * 2f;
            float r = 0.29f * v * (1f + 0.045f * wave * v) * (1f - 0.12f * aside * aside);
            return new Vector3(Mathf.Sin(a) * r, 0.012f + 0.085f * Mathf.Sin(Mathf.PI * Mathf.Lerp(0.14f, 1f, v)) * Mathf.Cos(a * 0.7f) + 0.009f * wave * Mathf.Sin(Mathf.PI * Mathf.Min(0.75f, v)) + over, Mathf.Cos(a) * r - 0.13f);
        }

        static void Fan(MeshKit.Builder b, Matrix4x4 to, bool bands)
        {
            if (bands)
            {
                foreach (var (from, till) in new[] { (0.42f, 0.5f), (0.68f, 0.79f) }) StrangerHuts.Sheet(b, 54, 2, (u, v) => to.MultiplyPoint3x4(Rib(u, Mathf.Lerp(from, till, v), 0.004f)));
                return;
            }
            StrangerHuts.Sheet(b, 54, 9, (u, v) => to.MultiplyPoint3x4(Rib(u, v, 0f)));
            // The two ears of the hinge.
            foreach (float s in new[] { -1f, 1f }) MeshKit.Sphere(b, to * MeshKit.TRS(new Vector3(s * 0.036f, 0.026f, -0.13f), new Vector3(0f, s * 24f, 0f), new Vector3(0.05f, 0.017f, 0.026f)), 10, 6);
        }

        static void Model(Transform t, int colour)
        {
            Village.Piece(t, "fan", MeshKit.Cached("war shell", b => Fan(b, Matrix4x4.identity, false)), CellAssets.part, Colours[colour].all);
            Village.Piece(t, "fan bands", MeshKit.Cached("war shell bands", b => Fan(b, Matrix4x4.identity, true)), CellAssets.part, Colours[colour].bands);
        }

        // ---------- On the beach ----------

        void Scatter()
        {
            float first = R(0f, 360f);
            for (int i = 0; i < Groups + 1; i++)
            {
                // (One group where your boat lies, so that you see at once what there is to find.)
                bool boat = i == Groups;
                float a = boat ? Mathf.Atan2(game.boat.beach.z, game.boat.beach.x) + (dice.Next(2) == 0 ? 1f : -1f) * R(0.022f, 0.03f) : (first + (i + R(-0.35f, 0.35f)) * 360f / Groups) * Mathf.Deg2Rad;
                int many = boat ? NearBoat : 1 + dice.Next(3);
                if (Sand(a) is not Vector3 at) continue;
                for (int k = 0; k < many; k++)
                {
                    var p = game.Ground(at + (k == 0 ? Vector3.zero : Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward * R(0.8f, 2.1f)));
                    if (!Fine(p)) continue;
                    var thing = new GameObject("shell").transform;
                    thing.SetParent(root, false);
                    Model(thing, all.Count % Colours.Length);
                    var s = new Shell { thing = thing, at = p, turn = Quaternion.FromToRotation(Vector3.up, Island.Normal(p.x, p.z)) * Quaternion.Euler(0f, R(0f, 360f), 0f), size = R(0.72f, 1.02f), glint = R(0f, 3f) };
                    Lay(s);
                    all.Add(s);
                }
            }
        }

        /// Where the sand is dry, just above the water.
        static bool Dry(float x, float z) { float dry = -Island.Depth(x, z); return Island.WaterY(x, z) == Island.SeaY && dry > 0.12f && dry < 1.3f; }
        bool Fine(Vector3 p) => Dry(p.x, p.z) && Island.Normal(p.x, p.z).y > 0.8f && game.finder.Stands(p) && game.Free(p, 0.35f);

        /// In this direction from the middle of the island.
        Vector3? Sand(float a)
        {
            float x = Mathf.Cos(a), z = Mathf.Sin(a), coast = Island.CoastAt(x, z);
            for (float k = 1f; k > 0.86f; k -= 0.005f)
            {
                var p = game.Ground(new Vector3(x, 0f, z) * coast * k);
                if (Fine(p)) return p;
            }
            return null;
        }

        void Lay(Shell s)
        {
            s.gone = -1f;
            s.thing.SetPositionAndRotation(s.at + Vector3.up * 0.02f, s.turn);
            s.thing.localScale = Vector3.one * s.size;
        }

        public void Step(float dt)
        {
            var you = game.player.transform.position;
            // (Not while you are carried home, or stand on the boat.)
            bool can = game.player.Able && !game.Sailing;
            foreach (var s in all)
            {
                float off = Flat(s.at - you).magnitude;
                if (!s.Lies)
                {
                    s.gone += dt;
                    if (s.gone < FlyFor)
                    {
                        // Up to you, smaller and smaller.
                        float k = s.gone / FlyFor;
                        s.thing.position = Vector3.Lerp(s.at, game.player.Middle + game.player.Look * new Vector3(0f, -0.2f, 0.25f), k * k) + Vector3.up * 0.35f * Mathf.Sin(k * Mathf.PI);
                        s.thing.localScale = Vector3.one * (s.size * (1f - 0.75f * k));
                    }
                    else if (s.gone > s.back && off > BackFrom) Lay(s);
                }
                else if (can && off < Reach && Mathf.Abs(s.at.y - you.y) < 1.6f) Pick(s);
                bool on = off < SeenFrom && (s.Lies || s.gone < FlyFor);
                if (s.thing.gameObject.activeSelf != on) s.thing.gameObject.SetActive(on);
                if (!s.Lies || off > 38f) continue;
                // A glint of the sun on it now and then.
                s.glint -= dt;
                if (s.glint > 0f) continue;
                s.glint = R(1.6f, 3.4f);
                game.sparks.Glint(s.at + new Vector3(R(-0.08f, 0.08f), 0.12f, R(-0.08f, 0.08f)), Mathf.Lerp(0.1f, 0.42f, off / 38f), new Color(1f, 0.95f, 0.78f, 1f));
            }
        }

        void Pick(Shell s)
        {
            s.gone = 0f;
            s.back = BackAfter * R(0.8f, 1.5f);
            Found(1);
            game.noises.Play(Noise.Part, null, 0.5f);
            game.look.puffs.Burst(s.at + Vector3.up * 0.1f, 0.08f, 5, 0.9f, 0.45f, 0.1f, new Color(1f, 0.95f, 0.82f, 0.7f), 2f);
        }

        void Found(int many)
        {
            bool first = War.found == 0;
            War.shells += many;
            War.found += many;
            if (first) camps.News("Shells! Keep them: some towns trust you for a gift of shells.");
        }

        // ---------- In the camps ----------

        /// A woven basket full of shells, somewhere in this camp.
        public static void Put(Camps camps, Camp c, Plot plot)
        {
            if ((plot.Room(-25f, 4.6f, 0.5f) ?? plot.Room(-25f, 7.6f, 0.5f, 2.6f) ?? plot.Room(-25f, 11f, 0.5f, 3.4f)) is not Vector3 p) return;
            var t = new GameObject("shell basket").transform;
            t.SetParent(c.root, false);
            t.SetPositionAndRotation(p, Quaternion.Euler(0f, c.index * 77f, 0f));
            c.heap = Basket(t, c.colour);
            c.basket = t;
            c.basketAt = p;
            c.shells = camps.game.Overseas ? OverSea : AtHome[Mathf.Min(c.index, AtHome.Length - 1)];
            var war = camps.game.data.war;
            if (war.BasketsOf(war.at).Contains(c.index)) c.shells = 0;
            c.heap.gameObject.SetActive(c.shells > 0);
            camps.Block(p, 0.3f, 0.55f);
            camps.game.finder.Changed(p, 1.5f);
        }

        /// (Gives back the shells in it.)
        public static Transform Basket(Transform t, Color colour)
        {
            const float high = 0.5f;
            float Wide(float k) => 0.32f + 0.1f * Mathf.Sin(k * 2.3f);
            Camps.Part(t, "shell basket", new Color(0.8f, 0.62f, 0.38f), b =>
            {
                // Rows of reeds, one over the other, open at the top.
                for (int i = 0; i < 9; i++) { float k = i / 8f; StrangerHuts.Tube(b, 26, 7, u => new Vector3(Mathf.Cos(u * StrangerHuts.Whole) * Wide(k), 0.03f + k * high, Mathf.Sin(u * StrangerHuts.Whole) * Wide(k)), u => 0.037f); }
                MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0.02f, 0f), new Vector3(-90f, 0f, 0f), Vector3.one), 20, 0.3f, 0.02f, 0.3f);
            });
            Camps.Part(t, "shell weave", new Color(0.6f, 0.42f, 0.26f), b =>
            {
                for (int i = 0; i < 14; i++) { float a = i * StrangerHuts.Whole / 14f; StrangerHuts.Tube(b, 8, 6, k => new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Wide(k) + 0.022f) + Vector3.up * (0.03f + k * high), k => 0.017f); }
                foreach (float s in new[] { -1f, 1f }) StrangerHuts.Bent(b, 14, 0.022f, k => new Vector3(s * (Wide(1f) + 0.03f + 0.1f * Mathf.Sin(k * Mathf.PI)), high - 0.02f + 0.12f * Mathf.Sin(k * Mathf.PI), (k - 0.5f) * 0.3f));
            });
            Camps.Part(t, "basket painted band", colour, b => StrangerHuts.Sheet(b, 40, 3, (u, v) => { float k = Mathf.Lerp(0.42f, 0.62f, v), r = Wide(k) + 0.043f + 0.006f * Mathf.Sin(v * Mathf.PI); return new Vector3(Mathf.Cos(u * StrangerHuts.Whole) * r, 0.03f + k * high, Mathf.Sin(u * StrangerHuts.Whole) * r); }));
            var heap = new GameObject("heap of shells").transform;
            heap.SetParent(t, false);
            // (What lies further down.)
            Village.Piece(heap, "fan", MeshKit.Cached("basket full", b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, high - 0.09f, 0f), Vector3.zero, new Vector3(0.36f, 0.12f, 0.36f)), 22, 8)), CellAssets.part, Colours[1].bands);
            for (int c = 0; c < Colours.Length * 2; c++)
            {
                int o = c % Colours.Length;
                bool bands = c >= Colours.Length;
                Village.Piece(heap, bands ? "fan bands" : "fan", MeshKit.Cached("basket shells " + c, b =>
                {
                    for (int i = o; i < 14; i += Colours.Length)
                    {
                        float a = i * 2.4f, r = 0.27f * Mathf.Sqrt(i / 13f);
                        Fan(b, MeshKit.TRS(new Vector3(Mathf.Cos(a) * r, high + 0.07f - r * r * 1.1f, Mathf.Sin(a) * r), new Vector3(-22f + i * 37 % 44, i * 101f, -18f + i * 53 % 36), Vector3.one * 0.6f), bands);
                    }
                }), CellAssets.part, bands ? Colours[o].bands : Colours[o].all);
            }
            return heap;
        }

        /// The basket at your feet that still has shells in it. (You can take them while they are still there, if they don't catch you.)
        public Camp AtBasket => camps.all.Find(c => c.shells > 0 && Flat(c.basketAt - game.player.transform.position).magnitude < BasketReach);

        public void Take(Camp c)
        {
            if (c.shells <= 0) return;
            int many = c.shells;
            c.shells = 0;
            c.heap.gameObject.SetActive(false);
            War.BasketsOf(War.at).Add(c.index);
            Found(many);
            game.noises.Play(Noise.Part, null, 0.9f);
            var puffs = game.look.puffs;
            for (int i = 0; i < 12; i++) puffs.Add(c.basketAt + Vector3.up * 0.55f, new Vector3(R(-0.9f, 0.9f), R(1.2f, 2.6f), R(-0.9f, 0.9f)), R(0.4f, 0.7f), 0.06f, 0.03f, Colours[i % 3].all, 6f);
            camps.News($"{many} shells out of their basket!");
            game.Save();
        }
    }
}

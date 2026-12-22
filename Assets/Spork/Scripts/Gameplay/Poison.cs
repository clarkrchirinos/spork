using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.Gameplay
{
    /// Poison trails: a cell with a toxin gland leaves little clouds of poison behind it as it swims. They hang in the water
    /// for a few seconds, fading, and sting anything else that swims into them. A trail never stings the cell that left it,
    /// and the player and their own kind never sting each other.
    public class PoisonTrail : MonoBehaviour
    {
        /// How long a puff lasts, and its size (times the cell's size).
        public const float Life = 4f, CloudSize = 1.5f;
        /// How much smaller (on top of its size) a small creature's trail is.
        public const float SmallTrail = 0.5f;
        /// How often a cell sitting in poison gets stung, and how much a sting hurts a creature (the player loses PlayerCell.PoisonShare).
        public const float StingGap = 0.8f, CreatureDamage = 8f;
        /// The least swimming (0 to 1) that leaves a trail: a cell sitting still leaves none.
        public const float LeakSwim = 0.15f;
        /// The poison clouds' colour: purple, like the toxin gland itself.
        public static readonly Color Purple = new Color(0.68f, 0.36f, 0.98f, 0.45f);

        public class Cloud
        {
            public Vector3 at;
            public float radius, age, life = Life;
            /// Who left it: the player or a creature.
            public Component owner;
            public bool ownerIsFriend;
            public Transform t;
            public Renderer r;
        }

        public readonly List<Cloud> clouds = new List<Cloud>();
        readonly Dictionary<Component, float> nextSting = new Dictionary<Component, float>();
        CellStageGame game;
        float clock;

        public void Init(CellStageGame g) => game = g;

        /// How far apart the puffs sit, as a share of their radius: well under 2, so they overlap into one steady stream.
        public const float Spacing = 0.6f;
        /// The most puffs one cell can add in one frame (filling in behind a fast swimmer).
        const int MaxPerFrame = 8;

        static bool IsSmall(Component owner) => owner is CreatureCell small && small.entry != null && small.entry.size == CreatureSize.Small;

        /// How long a puff from this cell lasts: a small creature's trail is shorter as well as thinner.
        public static float LifeFor(Component owner) => IsSmall(owner) ? Life * SmallTrail : Life;

        /// Called every frame by a swimming cell with a toxin gland: lays puffs behind it, close enough together that
        /// they join into one steady stream whatever the cell's size.
        public void Leak(Component owner, CellBody body, float swim)
        {
            if (swim < LeakSwim)
            {
                // Sitting still: the next swim starts a fresh stream rather than joining across the gap.
                lastDrop.Remove(owner);
                return;
            }
            var ot = owner.transform;
            float s = ot.localScale.x;
            var tail = ot.position - ot.forward * body.L * s * 0.95f;
            tail.y = 0f;
            // A small creature leaves a smaller trail still: thin puffs that fit its little body.
            float size = IsSmall(owner) ? s * SmallTrail : s;
            float radius = CloudSize * 0.5f * size, step = Mathf.Max(0.05f, radius * Spacing);
            if (!lastDrop.TryGetValue(owner, out var last) || (tail - last).magnitude > step * 20f)
            {
                Drop(owner, tail, radius);
                return;
            }
            for (int i = 0; i < MaxPerFrame && (tail - last).magnitude >= step; i++)
            {
                last += (tail - last).normalized * step;
                Drop(owner, last, radius);
            }
        }

        readonly Dictionary<Component, Vector3> lastDrop = new Dictionary<Component, Vector3>();

        void Drop(Component owner, Vector3 at, float radius)
        {
            lastDrop[owner] = at;
            bool friend = owner is PlayerCell || (owner is CreatureCell c && c.kin);
            var cloud = new Cloud { at = at, radius = radius, life = LifeFor(owner), owner = owner, ownerIsFriend = friend };
            if (game != null && game.blobMaterial != null)
            {
                var go = new GameObject("poison");
                go.transform.SetParent(transform, false);
                go.transform.position = at + Vector3.up * 0.2f;
                go.AddComponent<MeshFilter>().sharedMesh = FoodSpawner.Quad;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = game.blobMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                var mpb = new MaterialPropertyBlock();
                mpb.SetFloat("_Softness", 1f);
                mpb.SetFloat("_Wobble", 0.6f);
                r.SetPropertyBlock(mpb);
                cloud.t = go.transform;
                cloud.r = r;
            }
            clouds.Add(cloud);
            Show(cloud);
        }

        /// How much bigger than its radius a puff is drawn by now: it spreads a little as it ages.
        static float Spread(Cloud c) => 0.8f + 0.4f * Mathf.Sqrt(c.age / c.life);

        /// How strongly a puff shows, from 1 to 0: it fades over the last third of its life.
        static float Strength(Cloud c) => Mathf.Clamp01((1f - c.age / c.life) * 3f);

        /// A puff is soft: its edge is too faint to see, so only this share of it stings, and only until it has half faded.
        public const float StingShare = 0.6f, StingStrength = 0.5f;

        void Show(Cloud c)
        {
            if (c.t == null) return;
            // Puffs up a little as it spreads, and fades out toward the end.
            c.t.localScale = Vector3.one * c.radius * 2f * Spread(c);
            var cam = game != null && game.cam != null ? game.cam.Cam : null;
            if (cam != null) c.t.rotation = cam.transform.rotation;
            CellAssets.Tint(c.r, new Color(Purple.r, Purple.g, Purple.b, Purple.a * Strength(c) * Mathf.Clamp01(c.age * 8f + 0.3f)));
        }

        void Update()
        {
            if (game == null || game.mode != CellStageGame.Mode.Swimming) return;
            Step(Time.deltaTime);
        }

        /// Ages the clouds by dt seconds and stings anything sitting in someone else's poison.
        public void Step(float dt)
        {
            clock += dt;
            for (int i = clouds.Count - 1; i >= 0; i--)
            {
                var c = clouds[i];
                c.age += dt;
                if (c.age >= c.life || c.owner == null)
                {
                    if (c.t != null) CellAssets.Kill(c.t.gameObject);
                    clouds.RemoveAt(i);
                    continue;
                }
                Show(c);
            }
            if (game == null) return;
            var player = game.player;
            if (player != null && InPoison(player, player.body, true, out var from) && Ready(player)) player.Poisoned(from);
            if (game.creatures != null)
                foreach (var cr in game.creatures.creatures.ToArray())
                {
                    if (cr == null || !cr.Alive) continue;
                    if (InPoison(cr, cr.body, cr.kin, out var at) && Ready(cr)) cr.Hurt(CreatureDamage, at);
                }
        }

        bool Ready(Component who)
        {
            if (nextSting.TryGetValue(who, out var next) && clock < next) return false;
            nextSting[who] = clock + StingGap;
            return true;
        }

        /// True if this cell's body is in the part of a poison cloud that can be seen, left by someone it can be stung by.
        public bool InPoison(Component who, CellBody body, bool friend, out Vector3 from)
        {
            from = default;
            foreach (var c in clouds)
            {
                if (c.owner == who || (friend && c.ownerIsFriend)) continue;
                if (Strength(c) < StingStrength || !body.Contains(c.at, c.radius * Spread(c) * StingShare)) continue;
                from = c.at;
                return true;
            }
            return false;
        }

        /// Clears every cloud away (a new level).
        public void Clear()
        {
            foreach (var c in clouds) if (c.t != null) CellAssets.Kill(c.t.gameObject);
            clouds.Clear();
            lastDrop.Clear();
        }
    }
}

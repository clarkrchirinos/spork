using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using UnityEngine;

namespace Spork.CreatureStage
{
    /// One wild creature of the island: a member of a species living at a nest, or a giant roaming the forest and hills.
    public class WildCreature : MonoBehaviour
    {
        public enum State { Wander, Flee, Chase, Beaten, Social }

        public SpeciesEntry entry;
        public Nest nest;
        public CreatureBody body;
        public CreatureStats stats;
        public float size = 1f;
        public float health, maxHealth;
        public State state;
        public Vector3 velocity;
        public Vector3 home;
        /// Wandering: where it's heading, and when it picks somewhere new.
        public Vector3 goal;
        public float nextGoal, nextAttack, until, clock;
        /// Has it been beaten at least once? (Each creature gives its XP once.)
        public bool beatenOnce;
        /// Did the player attack it? Calm ones fight back, shy ones run.
        public bool angry;
        /// Gone for good: its whole species was beaten and it has left.
        public bool gone;
        /// Its little parts (eyes, claws, joints), which aren't drawn when it is too far off to see them.
        public readonly List<Renderer> small = new List<Renderer>();
        public bool smallShown = true;
        public void ShowSmall(bool on)
        {
            if (on == smallShown) return;
            smallShown = on;
            foreach (var r in small) if (r != null) r.enabled = on;
        }
        /// A number of its own, so creatures don't all wander the same way.
        public int seed;
        /// Befriended: it won't run, chase or be fought. Until interestAt it won't try making friends again.
        public bool friend;
        public float interestAt;
        /// In the player's pack: it follows the player and helps in fights (see Pack.cs).
        public bool inPack;
        /// Hunting: the creature a fierce one is after (and until when), or the one running from it.
        public WildCreature prey, hunter;
        /// Running from something that happened there (a rock from the sky, a fire).
        public Vector3? fear;
        public float huntUntil, nextHunt;
        /// How much it is flinching from a hit (1 just hit, 0 not).
        public float flinch;
        public float Height => body != null ? body.Height * size : size;

        public bool Giant => entry.kind == CreatureKind.Giant;
        public bool Awake => state != State.Beaten && gameObject.activeSelf;
        public string Name => entry.design.name;
        public float Radius => body != null ? Mathf.Max(0.3f, Mathf.Max(body.Skin.MaxWidth, body.Skin.Length * 0.3f) * size) : 0.5f * size;
        public float Speed => Giant ? stats.speed * Wildlife.GiantPace : stats.speed * Mathf.Lerp(1f, size, 0.3f);
        /// Bites already taken out of its body since it was beaten, and how many there are in it.
        public int bitesTaken;
        public int Bites => Giant ? Wildlife.GiantBites : Mathf.Clamp(Mathf.RoundToInt(Wildlife.BodyBites * size), 2, 6);
        public bool EatenUp => bitesTaken >= Bites;
        /// How hard it hits the player (health is 0..1).
        public float Damage => Giant ? Wildlife.GiantDamage : Mathf.Min(0.12f, 0.03f + 0.05f * Mathf.Max(0.3f, stats.Attack) * size);
        public Vector3 Position => transform.position;
    }

    /// A species' nest: a ring of sticks where its 3 to 5 creatures live.
    public class Nest
    {
        public int index;
        public SpeciesEntry entry;
        public Vector3 at;
        public Transform model;
        public readonly List<WildCreature> members = new List<WildCreature>();
        /// The whole species beaten (every creature at the nest beaten at least once): the nest is left empty.
        public bool beaten;
        /// The player has fought this species (so it can't be befriended any more).
        public bool fought;
        /// The player has been to this nest (or met its creatures): the arrow no longer points here.
        public bool met;
        /// The whole species befriended (every creature at the nest is a friend).
        public bool befriended;
        /// Any of its creatures a friend? Then the species can't be fought any more.
        public bool HasFriend => members.Exists(m => m.friend);
        public string Name => entry.design.name;
    }

    /// The island's other species: their nests, the creatures (wandering, running away, chasing and biting), fighting
    /// them, and the two giants. Shy ones run from a player sprinting at them or biting them; calm ones ignore you until you bite them;
    /// fierce ones attack anyone near their nest; giants roam the forest and hills and chase you if you come close.
    public partial class Wildlife : MonoBehaviour
    {
        public readonly List<Nest> nests = new List<Nest>();
        public readonly List<WildCreature> all = new List<WildCreature>();
        public readonly List<WildCreature> giants = new List<WildCreature>();
        /// The creature the player is making friends with (it stands still, faces the player and does its moves).
        public WildCreature socialWith;
        CreatureStageGame game;
        Island island;
        float clock;

        /// Nests: how many, how far apart, and how far from the player's nest.
        public const int MaxNests = 20;
        public const float NestGap = 38f, NestFromHome = 45f, NestRoam = 9f;
        /// Things further than this from the camera are hidden and stand still.
        public const float ActiveDistance = 150f;
        /// Parts smaller than this (metres across) aren't drawn further off than this: they'd be a dot or two.
        public const float SmallPart = 0.3f, SmallPartDistance = 45f;
        /// Shy ones run if the player sprints at them this close; fierce ones guard this far round their nest and give up the
        /// chase this far from it; giants notice the player this close and give up this far from where they roam.
        public const float ShyNotice = 9f, GuardRadius = 14f, ChaseGiveUp = 30f, GiantNotice = 16f, GiantGiveUp = 45f;
        public const float FleeTime = 4f, AttackGap = 1.2f, AttackReach = 0.7f;
        /// Health: a normal creature has this much times its size, a giant a lot more. The player's hit is HitBase plus its
        /// attack.
        public const float BaseHealth = 3f, GiantHealth = 40f, HitBase = 1f, HitPerAttack = 1.2f;
        public const float GiantDamage = 0.22f;
        /// Giants are slow and heavy: this share of the speed their legs would give, so you can walk away from one.
        public const float GiantPace = 0.5f;
        /// Eating a beaten creature: how many bites are in a normal-sized one (bigger ones have more) and in a giant.
        public const float BodyBites = 3f;
        public const int GiantBites = 12;
        /// A shy creature runs only from a player sprinting this straight at it (1 = dead straight, 0 = sideways).
        public const float ShyAim = 0.6f;
        /// How many of a fierce nest's creatures come after you at once when you come near.
        public const int Guards = 2;
        /// A beaten creature lies there this long, then gets up at its nest; a beaten giant comes back after this long.
        public const float GetUpAfter = 25f, GiantBackAfter = 180f;

        /// Fierce creatures go hunting shy and calm ones now and then: how long between hunts, how far they look, how long a
        /// chase lasts, how close the prey notices, and how fast the hunter runs (times its speed).
        public const float HuntGap = 45f, HuntSight = 65f, HuntTime = 22f, PreyNotice = 9f, HuntPace = 1.55f;
        /// How long a flinch takes to settle, and how much the body squashes.
        public const float FlinchTime = 0.25f, FlinchSquash = 0.14f;

        /// Where everybody lives on an island: each species' nest with its creatures, and the giants' grounds. (Always the same
        /// for the same island; the tribe stage asks too.)
        public static (List<(SpeciesEntry entry, Vector3 at, Vector3[] members)> nests, List<(SpeciesEntry entry, Vector3 at)> giants) Layout(Island island, int seed = 41)
        {
            var nests = new List<(SpeciesEntry entry, Vector3 at, Vector3[] members)>();
            var giants = new List<(SpeciesEntry entry, Vector3 at)>();
            var rnd = new System.Random(unchecked(seed + Island.Map));
            var species = SpeciesLibrary.All.FindAll(e => e.kind != CreatureKind.Giant);
            var big = SpeciesLibrary.All.FindAll(e => e.kind == CreatureKind.Giant);
            var taken = new List<Vector3>();
            for (int i = 0; i < species.Count && i < MaxNests; i++)
            {
                var area = (Area)(i % 3);
                if (!FindSpot(island, taken, rnd, area, true, out var at) && !FindSpot(island, taken, rnd, area, true, out at, true) && !FindSpot(island, taken, rnd, null, true, out at)) continue;
                taken.Add(at);
                var members = new Vector3[3 + i % 3];
                for (int k = 0; k < members.Length; k++)
                {
                    float a = k * Mathf.PI * 2f / members.Length + (float)rnd.NextDouble();
                    members[k] = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (3f + (float)rnd.NextDouble() * 3f);
                }
                nests.Add((species[i], at, members));
            }
            for (int i = 0; i < big.Count && i < 2; i++)
                if (FindSpot(island, taken, rnd, i == 0 ? Area.Hills : Area.Forest, false, out var at)) giants.Add((big[i], at));
            return (nests, giants);
        }

        public void Init(CreatureStageGame g, int seed = 41)
        {
            game = g;
            island = g.island;
            for (int c = transform.childCount - 1; c >= 0; c--) CellAssets.Kill(transform.GetChild(c).gameObject);
            nests.Clear(); all.Clear(); giants.Clear();
            var (homes, grounds) = Layout(island, seed);
            foreach (var (entry, at, members) in homes)
            {
                var nest = new Nest { index = nests.Count, entry = entry, at = at };
                nest.model = NestModel(at, entry.design.bodyColor, nests.Count);
                nests.Add(nest);
                foreach (var p in members)
                {
                    var w = Spawn(entry, p, at);
                    w.nest = nest;
                    nest.members.Add(w);
                }
            }
            foreach (var (entry, at) in grounds) giants.Add(Spawn(entry, at, at));
        }

        /// A dry, flat, open spot for a nest or a giant's roaming ground.
        static bool FindSpot(Island island, List<Vector3> nests, System.Random rnd, Area? area, bool nest, out Vector3 at, bool loose = false)
        {
            for (int tries = 0; tries < 600; tries++)
            {
                float x = ((float)rnd.NextDouble() * 2f - 1f) * Island.CoastRadius, z = ((float)rnd.NextDouble() * 2f - 1f) * Island.CoastRadius;
                if (Island.Out(x, z) > 0.78f) continue;
                if (area.HasValue && Island.AreaAt(x, z) != area.Value) continue;
                float y = Island.Height(x, z);
                if (y < Island.WaterY(x, z) + 1.5f || Island.Normal(x, z).y < 0.9f) continue;
                var p = new Vector3(x, y, z);
                if ((new Vector2(x, z) - Island.NestSpot).magnitude < NestFromHome) continue;
                if ((new Vector2(x, z) - Island.LakeSpot).magnitude < Island.LakeRadius + 10f) continue;
                if (island.InObstacle(p, 4f, out _)) continue;
                // Open, gentle ground all round, so the creatures can walk about and come after you.
                if (nest && !Gentle(x, z, y, loose)) continue;
                bool near = false;
                foreach (var n in nests) if ((n - p).magnitude < NestGap) { near = true; break; }
                if (nest && near) continue;
                at = p;
                return true;
            }
            at = Vector3.zero;
            return false;
        }

        static bool Gentle(float x, float z, float y, bool loose)
        {
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.PI / 6f;
                foreach (float r in loose ? new[] { 5f, 10f } : new[] { 6f, 12f, 18f })
                {
                    float sx = x + Mathf.Cos(a) * r, sz = z + Mathf.Sin(a) * r;
                    if (Island.Normal(sx, sz).y < (loose ? 0.72f : 0.85f) || Mathf.Abs(Island.Height(sx, sz) - y) > r * (loose ? 0.5f : 0.3f) || Island.Depth(sx, sz) > 0f) return false;
                }
            }
            return true;
        }

        public Transform NestModel(Vector3 at, Color tint, int seed) => NestModel(transform, at, tint, seed);

        /// A ring of twigs woven into each other, in a bed of straw; it lies on the slope.
        public static Transform NestModel(Transform parent, Vector3 at, Color tint, int seed)
        {
            var root = new GameObject("nest " + seed).transform;
            root.SetParent(parent, false);
            root.position = at;
            var ring = new GameObject("ring").transform;
            ring.SetParent(root, false);
            var up = Island.Normal(at.x, at.z);
            ring.rotation = Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, seed * 47f, 0f);
            var bark = Color.Lerp(Color.Lerp(Island.Bark, new Color(0.42f, 0.29f, 0.19f), 0.7f), tint, 0.1f);
            void Part(string name, Mesh mesh, Color c, TribeStage.Craft.Kind kind) => TribeStage.Craft.Piece(ring, name, mesh, c, kind);
            Part("sticks", MeshKit.Cached("nestSticks", b => Weave(b, 5, 46, 0.075f)), bark, TribeStage.Craft.Kind.Wood);
            Part("light sticks", MeshKit.Cached("nestLightSticks", b => Weave(b, 8, 38, 0.05f)), Color.Lerp(bark, new Color(0.86f, 0.7f, 0.46f), 0.55f), TribeStage.Craft.Kind.Wood);
            Part("straw", MeshKit.Cached("nestStraw", b =>
            {
                var r = new System.Random(3);
                float R(float a, float c) => a + (float)r.NextDouble() * (c - a);
                for (int i = 0; i < 150; i++)
                {
                    float a = R(0f, 6.2832f), d = Mathf.Sqrt(R(0.05f, 1f)) * 2.1f, way = a + R(0.7f, 2.4f), l = R(0.35f, 0.75f);
                    var mid = new Vector3(Mathf.Cos(a) * d, 0.03f + 0.12f * Mathf.InverseLerp(1.2f, 2.1f, d) + R(0f, 0.04f), Mathf.Sin(a) * d);
                    var along = new Vector3(Mathf.Cos(way), R(-0.05f, 0.09f), Mathf.Sin(way)) * l;
                    TribeStage.StrangerHuts.Tube(b, 2, 3, k => mid + along * (k - 0.5f) + Vector3.up * 0.05f * Mathf.Sin(k * Mathf.PI), k => 0.022f);
                }
            }), new Color(0.84f, 0.68f, 0.38f), TribeStage.Craft.Kind.Reeds);
            return root;
        }

        /// Bent twigs that go along a ring, over and under each other, some with an end sticking out.
        static void Weave(MeshKit.Builder b, int seed, int many, float thick)
        {
            var r = new System.Random(seed);
            float R(float a, float c) => a + (float)r.NextDouble() * (c - a);
            for (int i = 0; i < many; i++)
            {
                float from = i * 6.2832f / many + R(-0.1f, 0.1f), turn = R(0.5f, 0.95f) * (i % 3 == 0 ? -1f : 1f), wave = R(0f, 6f);
                float near = 2.2f + R(-0.24f, 0.24f), far = 2.2f + (i % 4 == 0 ? R(0.3f, 0.6f) : R(-0.24f, 0.24f)), low = R(0.05f, 0.4f), high = i % 4 == 0 ? R(0.4f, 0.75f) : R(0.05f, 0.42f), own = thick * R(0.7f, 1.2f);
                TribeStage.StrangerHuts.Tube(b, 6, 6, k =>
                {
                    float a = from + turn * k, d = Mathf.Lerp(near, far, k) + 0.07f * Mathf.Sin(k * 7f + wave);
                    return new Vector3(Mathf.Cos(a) * d, Mathf.Lerp(low, high, k) + 0.06f * Mathf.Sin(k * 6f + wave * 2f), Mathf.Sin(a) * d);
                }, k => own * Mathf.Lerp(1f, 0.35f, k));
            }
        }

        WildCreature Spawn(SpeciesEntry e, Vector3 at, Vector3 home)
        {
            var go = new GameObject(e.design.name);
            go.transform.SetParent(transform, false);
            var body = go.AddComponent<CreatureBody>();
            var w = go.AddComponent<WildCreature>();
            w.entry = e;
            w.body = body;
            CellAssets.shareTints = true;
            try { body.Build(e.design); }
            finally { CellAssets.shareTints = false; }
            body.groundAt = p => Island.Height(p.x, p.z);
            w.stats = CreatureStats.From(e.design);
            w.size = SpeciesLibrary.Scale(e.kind);
            go.transform.localScale = Vector3.one * w.size;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                var s = r.bounds.size;
                if (Mathf.Max(s.x, Mathf.Max(s.y, s.z)) < SmallPart) w.small.Add(r);
            }
            w.maxHealth = w.Giant ? GiantHealth : BaseHealth * w.size;
            w.health = w.maxHealth;
            w.home = home;
            w.seed = all.Count * 7919 + 13;
            at.y = Island.Height(at.x, at.z);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, (all.Count * 73f) % 360f, 0f));
            w.goal = at;
            w.nextGoal = all.Count * 0.37f % 3f;
            w.nextHunt = HuntGap * (0.6f + all.Count * 0.29f % 1f);
            all.Add(w);
            return w;
        }

        // ---------- Every step ----------

        public void Step(float dt, LandPlayer player, Camera cam)
        {
            clock += dt;
            var camAt = cam != null ? cam.transform.position : player.transform.position;
            foreach (var w in all)
            {
                bool near = (w.Position - camAt).sqrMagnitude < ActiveDistance * ActiveDistance;
                var r = w.gameObject;
                if (w.gone) { if (r.activeSelf) r.SetActive(false); continue; }
                bool show = near && !(w.state == WildCreature.State.Beaten && w.EatenUp);
                if (r.activeSelf != show) r.SetActive(show);
                if (show) w.ShowSmall((w.Position - camAt).sqrMagnitude < SmallPartDistance * SmallPartDistance);
                if (w.inPack && w.Awake) { if (!r.activeSelf) r.SetActive(true); StepPack(w, dt, player); continue; }
                if (!near) continue;
                StepOne(w, dt, player);
            }
            PushApart(player);
        }

        void StepOne(WildCreature w, float dt, LandPlayer player)
        {
            w.clock += dt;
            var p = player.transform.position;
            var toPlayer = new Vector3(p.x - w.Position.x, 0f, p.z - w.Position.z);
            float dist = toPlayer.magnitude;
            bool playerAround = player.health > 0f;
            if (w.flinch > 0f && w.state != WildCreature.State.Beaten)
            {
                // A hit squashes it for a moment.
                w.flinch = Mathf.Max(0f, w.flinch - dt / FlinchTime);
                float q = Mathf.Sin(w.flinch * Mathf.PI) * FlinchSquash;
                w.transform.localScale = new Vector3(1f + q, 1f - q, 1f + q) * w.size;
            }

            if (w.state == WildCreature.State.Beaten)
            {
                if (w.clock < w.until) return;
                // A species that has been beaten leaves its nest for good.
                if (w.nest != null && w.nest.beaten) { w.gone = true; w.gameObject.SetActive(false); return; }
                GetUp(w);
                return;
            }

            if (w.state == WildCreature.State.Social)
            {
                if (dist > 0.01f) w.transform.rotation = Quaternion.RotateTowards(w.transform.rotation, Quaternion.LookRotation(toPlayer / dist), 300f * dt);
                w.velocity = Vector3.zero;
                w.body.walk = 0f;
                w.body.Tick(dt, 0f);
                w.body.Animate(w.clock);
                return;
            }
            // Making friends with one of their nest, or having a friend there: the others don't mind you being there. (You
            // can't fight a species you have a friend in, so it mustn't fight you either.)
            bool welcome = w.friend || (w.nest != null && w.nest.HasFriend) || (socialWith != null && socialWith.nest != null && socialWith.nest == w.nest && !w.angry);
            if (welcome && w.state == WildCreature.State.Chase && (!w.angry || w.nest.HasFriend)) { w.state = WildCreature.State.Wander; w.angry = false; w.goal = w.home; }
            if (w.entry.kind == CreatureKind.Fierce) StepHunt(w);

            // What it wants to do now.
            if (!welcome) switch (w.entry.kind)
            {
                case CreatureKind.Shy:
                    if (w.state != WildCreature.State.Flee && playerAround && dist < ShyNotice * w.size + player.Radius && (RunningAt(player, -toPlayer) || w.angry))
                        Flee(w);
                    break;
                case CreatureKind.Calm:
                    if (w.angry && playerAround) w.state = WildCreature.State.Chase;
                    break;
                case CreatureKind.Fierce:
                    // Guarding: only the nearest few go after you, so there's time to run.
                    if (playerAround && (w.angry || (new Vector3(p.x - w.home.x, 0f, p.z - w.home.z).magnitude < GuardRadius && Chasers(w.nest) < Guards && GuardRank(w, p) < Guards)))
                        w.state = WildCreature.State.Chase;
                    break;
                case CreatureKind.Giant:
                    if (playerAround && (w.angry || dist < GiantNotice)) w.state = WildCreature.State.Chase;
                    break;
            }
            if (w.state == WildCreature.State.Flee && w.clock > w.until) { w.state = WildCreature.State.Wander; w.angry = false; w.hunter = null; w.fear = null; }
            if (w.state == WildCreature.State.Chase)
            {
                float fromHome = new Vector3(p.x - w.home.x, 0f, p.z - w.home.z).magnitude;
                if (!playerAround || fromHome > (w.Giant ? GiantGiveUp : ChaseGiveUp)) { w.state = WildCreature.State.Wander; w.angry = false; w.goal = w.home; }
            }

            // Where it goes.
            Vector3 wish = Vector3.zero;
            float speed = w.Speed * 0.4f;
            switch (w.state)
            {
                case WildCreature.State.Wander:
                    if (w.clock >= w.nextGoal)
                    {
                        float roam = w.Giant ? 40f : NestRoam;
                        float a = (w.clock * 1.37f + w.seed * 0.71f) % (Mathf.PI * 2f);
                        float d = roam * (0.3f + 0.7f * Mathf.Repeat(w.clock * 0.53f + w.seed * 0.13f, 1f));
                        w.goal = w.home + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * d;
                        w.nextGoal = w.clock + 3f + Mathf.Repeat(w.seed * 0.37f + w.clock, 4f);
                    }
                    var toGoal = w.goal - w.Position; toGoal.y = 0f;
                    if (toGoal.magnitude > 0.8f) wish = toGoal.normalized;
                    if (w.prey != null)
                    {
                        // Hunting: straight at the prey, and a bite when it gets there.
                        var tp = w.prey.Position - w.Position; tp.y = 0f;
                        wish = tp.normalized;
                        speed = w.Speed * HuntPace;
                        if (tp.magnitude < w.Radius + w.prey.Radius + AttackReach * w.size) Catch(w);
                    }
                    break;
                case WildCreature.State.Flee:
                    wish = dist > 0.01f ? -toPlayer / dist : w.transform.forward;
                    if (w.hunter != null)
                    {
                        var th = w.Position - w.hunter.Position; th.y = 0f;
                        if (th.sqrMagnitude > 1e-4f) wish = th.normalized;
                    }
                    if (w.fear.HasValue)
                    {
                        var tf = w.Position - w.fear.Value; tf.y = 0f;
                        if (tf.sqrMagnitude > 1e-4f) wish = tf.normalized;
                    }
                    speed = w.Speed * 1.5f;
                    break;
                case WildCreature.State.Chase:
                    // A pack friend nearer than the player gets bitten instead.
                    var pf = CloserPackFriend(w, dist);
                    if (pf != null)
                    {
                        var tv = pf.Position - w.Position; tv.y = 0f;
                        float dv = tv.magnitude, rv = w.Radius + pf.Radius + AttackReach * w.size;
                        if (dv > rv * 0.85f) wish = tv / Mathf.Max(0.01f, dv);
                        speed = w.Speed * 1.15f;
                        if (dv < rv && w.clock >= w.nextAttack)
                        {
                            w.nextAttack = w.clock + AttackGap;
                            w.body.MouthVisual?.Act(w.clock);
                            HurtPackFriend(pf, w);
                        }
                        break;
                    }
                    float reach = w.Radius + player.Radius + AttackReach * w.size;
                    if (dist > reach * 0.85f) wish = toPlayer / Mathf.Max(0.01f, dist);
                    speed = w.Speed * 1.15f;
                    // (Not if the player is up in the air, out of its reach.)
                    if (dist < reach && p.y - w.Position.y < w.Height + AttackReach * w.size)
                    {
                        // Face the player and bite.
                        if (dist > 0.01f) w.transform.rotation = Quaternion.RotateTowards(w.transform.rotation, Quaternion.LookRotation(toPlayer / dist), 400f * dt);
                        if (w.clock >= w.nextAttack)
                        {
                            w.nextAttack = w.clock + AttackGap;
                            w.body.MouthVisual?.Act(w.clock);
                            game.WildHitsPlayer(w);
                        }
                    }
                    break;
            }

            MoveBy(w, wish, speed, dt);
        }

        /// Walks a creature toward wish (a direction, or zero to stop) at up to speed: round rocks and up gentle slopes,
        /// never into deep water. Then its legs step and it faces where it goes.
        void MoveBy(WildCreature w, Vector3 wish, float speed, float dt)
        {
            w.velocity = Vector3.Lerp(w.velocity, wish * speed, 1f - Mathf.Exp(-6f * dt));
            var from = w.Position;
            var to = from + w.velocity * dt;
            var pos = island.Move(from, to, w.Radius * 0.6f, false);
            // Blocked by a cliff or a rock: try going round, a bit to one side or the other.
            var step = to - from;
            if (step.sqrMagnitude > 1e-6f && (new Vector2(pos.x - from.x, pos.z - from.z)).sqrMagnitude < step.sqrMagnitude * 0.04f)
            {
                foreach (float turn in SideTurns)
                {
                    var side = from + Quaternion.Euler(0f, turn, 0f) * step;
                    var tried = island.Move(from, side, w.Radius * 0.6f, false);
                    if ((new Vector2(tried.x - from.x, tried.z - from.z)).sqrMagnitude > step.sqrMagnitude * 0.25f) { pos = tried; break; }
                }
                if (w.state == WildCreature.State.Wander) w.nextGoal = w.clock;
            }
            if (Island.Depth(pos.x, pos.z) > Island.WadeDepth * 0.5f) { pos = from; w.goal = w.home; }
            pos.y = Island.Height(pos.x, pos.z);
            w.transform.position = pos;
            var face = new Vector3(w.velocity.x, 0f, w.velocity.z);
            if (face.magnitude > 0.25f && wish != Vector3.zero)
                w.transform.rotation = Quaternion.RotateTowards(w.transform.rotation, Quaternion.LookRotation(face.normalized), 240f * dt);
            float sp = face.magnitude;
            w.body.walk = Mathf.Clamp01(sp / Mathf.Max(0.1f, w.Speed));
            w.body.airborne = false;
            w.body.Tick(dt, sp / w.size);
            w.body.Animate(w.clock);
        }

        static readonly float[] SideTurns = { 50f, -50f, 95f, -95f };

        /// How many of a nest's creatures are chasing the player now.
        static int Chasers(Nest n)
        {
            if (n == null) return 0;
            int c = 0;
            foreach (var m in n.members) if (m.state == WildCreature.State.Chase) c++;
            return c;
        }

        /// How many of a nest's creatures are nearer the player than this one.
        static int GuardRank(WildCreature w, Vector3 player)
        {
            if (w.nest == null) return 0;
            float mine = (w.Position - player).sqrMagnitude;
            int rank = 0;
            foreach (var m in w.nest.members) if (m != w && m.Awake && (m.Position - player).sqrMagnitude < mine) rank++;
            return rank;
        }

        /// Is the player sprinting toward something in this direction from it? (Walking up, or running past, doesn't count.)
        static bool RunningAt(LandPlayer player, Vector3 way)
        {
            var v = new Vector3(player.velocity.x, 0f, player.velocity.z);
            return player.Sprinting && v.sqrMagnitude > 0.25f && Vector3.Dot(v.normalized, way.normalized) > ShyAim;
        }

        void Flee(WildCreature w)
        {
            w.state = WildCreature.State.Flee;
            w.until = w.clock + FleeTime;
            w.hunter = null;
            w.fear = null;
        }

        /// Something frightening happens there: whoever is this near runs away from it. (Not the giants, nor your pack.)
        public int Scare(Vector3 from, float within)
        {
            int ran = 0;
            foreach (var w in all)
            {
                if (w.gone || w.Giant || w.inPack || !w.Awake || w.state == WildCreature.State.Social) continue;
                if (new Vector2(w.Position.x - from.x, w.Position.z - from.z).magnitude > within + w.Radius) continue;
                Flee(w);
                w.fear = from;
                ran++;
            }
            return ran;
        }

        // ---------- Hunting ----------

        /// May this creature be hunted by a fierce one? Never a friend, a species with a friend in it, or one being befriended.
        static bool Huntable(WildCreature o) => o.Awake && !o.friend && !o.inPack && !o.gone && o.state != WildCreature.State.Social
            && (o.entry.kind == CreatureKind.Shy || o.entry.kind == CreatureKind.Calm) && (o.nest == null || !o.nest.HasFriend);

        /// Now and then a fierce creature with nothing better to do goes after the nearest shy or calm one. Its prey runs.
        void StepHunt(WildCreature w)
        {
            if (w.prey != null)
            {
                bool over = w.state != WildCreature.State.Wander || !Huntable(w.prey) || w.clock > w.huntUntil;
                if (!over)
                {
                    float d = (w.prey.Position - w.Position).magnitude;
                    if (d < PreyNotice && w.prey.state == WildCreature.State.Wander)
                    {
                        Flee(w.prey);
                        w.prey.hunter = w;
                    }
                    return;
                }
                EndHunt(w);
                return;
            }
            if (w.clock < w.nextHunt || w.state != WildCreature.State.Wander || w.friend) return;
            w.nextHunt = w.clock + HuntGap;
            float best = HuntSight * HuntSight;
            foreach (var o in all)
            {
                if (!Huntable(o)) continue;
                float d = (o.Position - w.Position).sqrMagnitude;
                if (d < best) { best = d; w.prey = o; }
            }
            if (w.prey != null) w.huntUntil = w.clock + HuntTime;
        }

        void EndHunt(WildCreature w)
        {
            if (w.prey != null && w.prey.hunter == w) w.prey.hunter = null;
            w.prey = null;
            w.nextHunt = w.clock + HuntGap;
            w.goal = w.home;
            w.nextGoal = w.clock + 12f;
        }

        /// A hunter got its prey: it falls over and leaves meat. The player gets nothing for it (except the meat, if quick),
        /// and it is back at its nest later like any beaten creature.
        public void Catch(WildCreature w)
        {
            var o = w.prey;
            EndHunt(w);
            if (o == null) return;
            w.body.MouthVisual?.Act(w.clock);
            o.hunter = null;
            o.health = 0f;
            Topple(o, GetUpAfter);
            game.food.DropMeat(o.Position);
        }

        /// Creatures and the player don't walk through each other: the smaller one is pushed out.
        void PushApart(LandPlayer player)
        {
            var p = player.transform.position;
            foreach (var w in all)
            {
                if (!w.Awake || w.inPack) continue;
                var d = new Vector3(p.x - w.Position.x, 0f, p.z - w.Position.z);
                // (Jumping or gliding over one doesn't push it.)
                if (p.y - w.Position.y > w.Height) continue;
                float min = (w.Radius + player.Radius) * 0.8f;
                if (d.sqrMagnitude > min * min || d.sqrMagnitude < 1e-6f) continue;
                float m = d.magnitude;
                var push = d / m * (min - m);
                float share = w.size > player.size ? 1f : 0.5f;
                p += push * share;
                var wp = w.Position - push * (1f - share);
                wp.y = Island.Height(wp.x, wp.z);
                w.transform.position = wp;
            }
            p = island.Move(player.transform.position, p, player.Radius * 0.6f, !player.grounded);
            if (player.grounded) p.y = Island.Height(p.x, p.z);
            player.transform.position = p;
        }

        // ---------- Fighting ----------

        /// The awake creature the player can hit right now (in front of it and within reach, or behind it with a tail
        /// club), or null.
        /// The one being fought already (prefer) wins if it's still in reach; otherwise the one most in front.
        public WildCreature InReach(LandPlayer player, float extra = 0f, WildCreature prefer = null, bool forFight = true)
        {
            WildCreature best = null;
            float bestD = float.MaxValue;
            var p = player.transform.position;
            foreach (var w in all)
            {
                if (!w.Awake) continue;
                // Friends, and every creature of a befriended species, can't be fought.
                if (forFight && (w.friend || (w.nest != null && w.nest.HasFriend))) continue;
                var d = new Vector3(w.Position.x - p.x, 0f, w.Position.z - p.z);
                float dist = d.magnitude;
                float reach = w.Radius + player.Radius + AttackReach * player.size + extra;
                if (dist > reach) continue;
                float facing = dist > 0.01f ? Vector3.Dot(player.transform.forward, d / dist) : 1f;
                if (facing < 0.1f && player.stats.club <= 0f) continue;
                if (w == prefer) return w;
                float score = dist * (1.6f - facing);
                if (score < bestD) { bestD = score; best = w; }
            }
            return best;
        }

        /// The player hits a creature with its best attack. Returns the damage done.
        public float Hit(WildCreature w, float attack)
        {
            float dmg = HitBase + HitPerAttack * attack;
            w.health = Mathf.Max(0f, w.health - dmg);
            w.angry = true;
            w.flinch = 1f;
            if (w.nest != null) w.nest.fought = true;
            if (w.entry.kind == CreatureKind.Shy) Flee(w);
            if (w.health <= 0f) Beat(w);
            return dmg;
        }

        /// Falls over onto its side, and lies there for a while.
        void Topple(WildCreature w, float lies)
        {
            w.state = WildCreature.State.Beaten;
            w.until = w.clock + lies;
            w.velocity = Vector3.zero;
            w.flinch = 0f;
            w.transform.localScale = Vector3.one * w.size;
            w.transform.rotation = Quaternion.LookRotation(w.transform.forward) * Quaternion.Euler(0f, 0f, 80f);
            w.transform.position += Vector3.up * w.Radius * 0.4f;
            w.body.walk = 0f;
        }

        void Beat(WildCreature w)
        {
            Topple(w, w.Giant ? GiantBackAfter : GetUpAfter);
            game.food.DropMeat(w.Position);
            if (w.Giant) game.BeatGiant(w);
            else
            {
                bool first = !w.beatenOnce;
                w.beatenOnce = true;
                var n = w.nest;
                bool whole = n != null && !n.beaten && n.members.TrueForAll(m => m.beatenOnce);
                if (whole) n.beaten = true;
                game.BeatCreature(w, first, whole);
            }
        }

        void GetUp(WildCreature w)
        {
            w.state = WildCreature.State.Wander;
            w.bitesTaken = 0;
            w.transform.localScale = Vector3.one * w.size;
            w.health = w.maxHealth;
            w.angry = false;
            var at = w.home + new Vector3(Mathf.Cos(w.seed), 0f, Mathf.Sin(w.seed)) * 3f;
            at.y = Island.Height(at.x, at.z);
            w.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, w.seed * 31f % 360f, 0f));
            w.goal = at;
        }

        /// The player was beaten: everyone chasing it calms down.
        public void CalmDown()
        {
            foreach (var w in all)
                if (w.state == WildCreature.State.Chase || w.state == WildCreature.State.Flee) { w.state = WildCreature.State.Wander; w.angry = false; w.goal = w.home; }
        }

        // ---------- Eating the beaten ----------

        /// The beaten creature's body the mouth can reach, or null. Friends aren't food.
        public WildCreature BodyInReach(Vector3 mouth, float reach)
        {
            WildCreature best = null;
            float bestD = float.MaxValue;
            foreach (var w in all)
            {
                if (w.state != WildCreature.State.Beaten || w.friend || w.gone || w.EatenUp || !w.gameObject.activeSelf) continue;
                float d = new Vector2(w.Position.x - mouth.x, w.Position.z - mouth.z).magnitude;
                if (d < reach + w.Radius && d < bestD) { best = w; bestD = d; }
            }
            return best;
        }

        /// Takes one bite out of a beaten creature: it gets smaller, and after the last bite nothing is left. (Later
        /// another one turns up at its nest, as with any beaten creature.) It stays lying there while it's being eaten.
        public void EatBody(WildCreature w)
        {
            w.bitesTaken++;
            w.until = Mathf.Max(w.until, w.clock + BodyStays);
            if (w.EatenUp) { w.gameObject.SetActive(false); return; }
            w.transform.localScale = Vector3.one * w.size * Mathf.Lerp(1f, 0.5f, w.bitesTaken / (float)w.Bites);
        }
        /// How long a body stays after a bite, at least.
        public const float BodyStays = 6f;


    }
}

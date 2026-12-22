using System.Collections.Generic;
using Spork.Fish;
using UnityEngine;

namespace Spork.FishStage
{
    /// One other fish in the bay: a wild prey fish, peer or predator, one of the player's friends, or the intruder.
    public class FishCreature : MonoBehaviour
    {
        public enum Role { Wild, Friend, Intruder }

        public FishEntry entry;
        public FishBody body;
        public FishStats stats;
        public Role role;
        public float scale = 1f;
        public float health, maxHealth;
        public Vector3 velocity;
        public int school;
        /// This fish's own clock (it starts at a random time, so they don't all move together). Every "until" below is on
        /// it, never on the stage's clock.
        public float clock;

        public Vector3 wanderTo;
        public float wanderUntil;
        /// Running away from something until this time.
        public float fleeUntil;
        public Vector3 fleeFrom;
        /// Fighting back at the player until this time (after being bitten).
        public float angryUntil;
        /// Predators: chasing the player until this time, resting until this time, and blind to the player until this time (ink).
        public float chaseUntil, restUntil, lostUntil;
        public float biteReadyAt;
        /// The intruder: how often it's been scared or bitten, and whether it's leaving the cave.
        public int scares;
        public float scareReadyAt;
        public bool leaving;
        /// Friends: which place in the line behind the player.
        public int slot;
        /// Something to attack (friends helping the player; peers hunting prey).
        public FishCreature prey;

        public FishKind Kind => entry.kind;
        public float Radius => body.Radius * scale * 0.8f;
        public bool CanEnterCave => Kind != FishKind.Predator;
        public bool Dead => health <= 0f;

        public void Setup(FishEntry e, Role r, float size)
        {
            entry = e;
            role = r;
            scale = size;
            body = GetComponent<FishBody>();
            if (body == null) body = gameObject.AddComponent<FishBody>();
            body.Build(e.design);
            stats = FishStats.From(e.design);
            transform.localScale = Vector3.one * scale;
            maxHealth = health = r == Role.Intruder ? 1f : FishLibrary.Health(e.kind);
            clock = Random.value * 5f;
        }

        public void Bite() => body.Mouth?.Act(clock);
    }

    /// Spawns and runs every other fish: the wild ones (and their comebacks), the player's friends and the intruder.
    public class FishCreatures : MonoBehaviour
    {
        public readonly List<FishCreature> all = new List<FishCreature>();
        public FishCreature intruder;

        /// True while a wild predator is chasing the player (and can still see it).
        public bool PredatorChasing => all.Exists(c => c != null && c.Kind == FishKind.Predator && c.role == FishCreature.Role.Wild && c.chaseUntil > 0f && c.clock < c.chaseUntil && c.clock >= c.lostUntil);
        FishStageGame game;
        float clock;
        readonly List<(FishEntry entry, float at)> comebacks = new List<(FishEntry, float)>();
        readonly System.Random rnd = new System.Random(31);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        /// How fast each kind swims compared to its own top speed when just wandering.
        public const float WanderPace = 0.45f, FleeDistance = 12f, ChaseDistance = 22f, ChaseTime = 12f, RestTime = 6f;
        /// Bites: how much of the player's health a predator's or angry peer's bite takes, and the wait between bites.
        public const float PredatorBite = 0.2f, PeerBite = 0.1f, IntruderBite = 0.05f, BiteWait = 2f;
        /// The player's bite: damage for a bite stat of 1.
        public const float PlayerBite = 0.35f;
        /// The intruder leaves after this many bites or scares.
        public const int ScaresToLeave = 3;
        public const float ComebackTime = 30f;
        /// How far the intruder has to get from the cave before it counts as gone.
        public static float GoneDistance => Bay.CaveOuter + 8f;

        public void Init(FishStageGame g)
        {
            game = g;
            Rebuild();
        }

        /// Clears the wild fish and spawns every design in the library again.
        public void Rebuild()
        {
            for (int i = all.Count - 1; i >= 0; i--)
                if (all[i].role == FishCreature.Role.Wild) Remove(all[i]);
            comebacks.Clear();
            int school = 0;
            foreach (var e in FishLibrary.All)
            {
                int n = FishLibrary.SpawnCount(e.kind);
                Vector3 centre = SpawnSpot(e.kind);
                for (int i = 0; i < n; i++)
                {
                    // Prey swim in little groups of six.
                    if (e.kind == FishKind.Prey && i % 6 == 0) { centre = SpawnSpot(e.kind); school++; }
                    var at = e.kind == FishKind.Prey ? centre + Random.insideUnitSphere * 3f : SpawnSpot(e.kind);
                    var c = Spawn(e, FishCreature.Role.Wild, FishLibrary.Scale(e.kind, PlayerSize), at);
                    c.school = e.kind == FishKind.Prey ? school : -1;
                }
            }
        }

        /// A random spot in open water, away from the player. Predators keep to the deeper half of the bay.
        public Vector3 SpawnSpot(FishKind kind)
        {
            var player = game.player != null ? game.player.transform.position : Bay.StartSpot;
            for (int tries = 0; tries < 40; tries++)
            {
                float zMax = kind == FishKind.Predator ? 15f : Bay.ShoreZ - 25f;
                var x = R(-Bay.HalfWidth + 10f, Bay.HalfWidth - 10f);
                var z = R(Bay.DeepZ + 10f, zMax);
                float floor = Bay.SeabedY(x, z);
                var p = new Vector3(x, Mathf.Lerp(floor + 2f, Bay.WaterY - 2f, R(0.2f, 0.7f)), z);
                if (game.bay.Blocked(p, 3f) || game.bay.InCave(p)) continue;
                if ((p - player).magnitude < 35f && tries < 35) continue;
                if (floor > Bay.WaterY - 4f) continue;
                return p;
            }
            return new Vector3(0f, -10f, -60f);
        }

        public FishCreature Spawn(FishEntry e, FishCreature.Role role, float size, Vector3 at)
        {
            var go = new GameObject(e.design.name + (role == FishCreature.Role.Wild ? "" : " (" + role + ")"));
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, R(0f, 360f), 0f));
            var c = go.AddComponent<FishCreature>();
            c.Setup(e, role, size);
            c.wanderTo = at;
            all.Add(c);
            return c;
        }

        public void Remove(FishCreature c)
        {
            all.Remove(c);
            if (c == intruder) intruder = null;
            if (c != null) Spork.Cell.CellAssets.Kill(c.gameObject);
        }

        // ---------- Friends ----------

        public int FriendCount => all.FindAll(c => c.role == FishCreature.Role.Friend).Count;

        /// A friend of the player's own kind joins (one for each brain segment).
        public FishCreature AddFriend()
        {
            var p = game.player.transform;
            var c = Spawn(new FishEntry { design = game.player.design.Clone(), kind = FishKind.Peer }, FishCreature.Role.Friend, 0.85f,
                game.bay.Constrain(p.position - p.forward * 6f + Random.insideUnitSphere * 2f, 1f));
            c.slot = FriendCount - 1;
            return c;
        }

        /// The friends take on the player's new look after the editor.
        public void UpdateFriends()
        {
            foreach (var c in all)
                if (c.role == FishCreature.Role.Friend)
                {
                    c.entry.design = game.player.design.Clone();
                    c.Setup(c.entry, FishCreature.Role.Friend, c.scale);
                }
        }

        // ---------- The intruder ----------

        /// A rival fish about the player's size turns up inside the player's cave.
        public FishCreature SpawnIntruder()
        {
            var e = FishLibrary.All.Find(x => x.kind == FishKind.Peer) ?? FishLibrary.Defaults()[1];
            var entry = e.Clone();
            entry.design.bodyColor = Color.Lerp(entry.design.bodyColor, new Color(0.8f, 0.15f, 0.2f), 0.45f);
            intruder = Spawn(entry, FishCreature.Role.Intruder, 1.05f, game.bay.caveCentre + Vector3.down * 0.5f);
            return intruder;
        }

        /// Scares or hurts the intruder once (a bite, a sprint into it, or ink). Enough of them and it leaves.
        public void Scare(FishCreature c)
        {
            if (c == null || c.role != FishCreature.Role.Intruder || c.leaving || clock < c.scareReadyAt) return;
            c.scares++;
            c.scareReadyAt = clock + 0.8f;
            c.fleeUntil = c.clock + 1.2f;
            c.fleeFrom = game.player.transform.position;
            if (c.scares >= ScaresToLeave || c.health <= 0f)
            {
                c.leaving = true;
                game.hud.Toast("The intruder is leaving your cave!");
            }
        }

        // ---------- Hurting and killing ----------

        /// The player bit a fish. Small prey is swallowed whole; anything else is hurt, and fights back or flees.
        public void PlayerBit(FishCreature c, float damage)
        {
            if (c.role == FishCreature.Role.Friend) return;
            if (c.role == FishCreature.Role.Intruder)
            {
                c.health -= damage;
                Scare(c);
                c.angryUntil = c.clock + 3f;
                return;
            }
            if (c.Kind == FishKind.Prey && c.scale <= game.player.size * 0.5f + 0.01f)
            {
                game.SwallowFish(c);
                Kill(c, false);
                return;
            }
            c.health -= damage;
            // Peers with a bite fight back for a while; everything else (and the badly hurt) flees.
            if (c.stats.CanEatMeat && c.health > c.maxHealth * 0.35f) c.angryUntil = c.clock + 6f;
            else { c.fleeUntil = c.clock + 6f; c.fleeFrom = game.player.transform.position; }
            if (c.Kind == FishKind.Predator) { c.chaseUntil = c.clock + ChaseTime; c.restUntil = 0f; }
            if (c.health <= 0f) Kill(c, true);
        }

        /// A wild fish dies: it breaks into meat (more for bigger ones) and another like it comes back later.
        public void Kill(FishCreature c, bool dropMeat)
        {
            if (dropMeat)
            {
                int pieces = c.Kind == FishKind.Predator ? 4 : c.Kind == FishKind.Prey ? 1 : 2;
                for (int i = 0; i < pieces; i++) game.food.DropMeat(c.transform.position + Random.insideUnitSphere * c.Radius);
            }
            if (c.role == FishCreature.Role.Wild) comebacks.Add((c.entry, clock + ComebackTime));
            Remove(c);
        }

        /// The fish whose body is closest to a point and within reach, or null.
        public FishCreature Touching(Vector3 point, float reach, FishCreature.Role? only = null)
        {
            FishCreature best = null;
            float bestD = reach;
            foreach (var c in all)
            {
                if (only != null && c.role != only) continue;
                if (only == null && c.role == FishCreature.Role.Friend) continue;
                float d = (c.transform.position - point).magnitude - c.Radius;
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        /// The nearest small fish a meat-eater could catch, or null.
        public FishCreature NearestPrey(Vector3 from)
        {
            FishCreature best = null;
            float bestD = float.MaxValue;
            foreach (var c in all)
            {
                if (c == null || c.Kind != FishKind.Prey || c.role != FishCreature.Role.Wild) continue;
                float d = (c.transform.position - from).sqrMagnitude;
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        // ---------- Running ----------

        float PlayerSize => game.player != null ? game.player.size : 1f;

        public void Step(float dt)
        {
            clock += dt;
            // Peers are always the player's size, so they grow when it does.
            foreach (var c in all)
                if (c != null && c.role == FishCreature.Role.Wild && c.Kind == FishKind.Peer && Mathf.Abs(c.scale - PlayerSize) > 0.001f)
                {
                    c.scale = PlayerSize;
                    c.transform.localScale = Vector3.one * c.scale;
                }
            for (int i = comebacks.Count - 1; i >= 0; i--)
                if (clock >= comebacks[i].at)
                {
                    var e = comebacks[i].entry;
                    comebacks.RemoveAt(i);
                    Spawn(e, FishCreature.Role.Wild, FishLibrary.Scale(e.kind, PlayerSize), SpawnSpot(e.kind));
                }
            for (int i = all.Count - 1; i >= 0; i--)
            {
                if (i >= all.Count) continue;
                var c = all[i];
                if (c == null) { all.RemoveAt(i); continue; }
                Think(c, dt);
                Move(c, dt);
            }
            Separate();
        }

        Vector3 want;
        float pace;

        void Think(FishCreature c, float dt)
        {
            c.clock += dt;
            var player = game.player;
            var pp = player.transform.position;
            var me = c.transform.position;
            float toPlayer = (pp - me).magnitude;
            bool playerHidden = game.ink.Hiding || game.bay.InCave(pp) || game.Dying;
            pace = WanderPace;
            want = c.wanderTo - me;

            switch (c.role)
            {
                case FishCreature.Role.Friend:
                {
                    // Help with a fight the player started, otherwise keep to a place in a loose line behind it.
                    if (c.prey != null && c.stats.CanEatMeat && (c.prey.transform.position - pp).magnitude < 15f)
                    {
                        Attack(c, c.prey, 0f, dt);
                        return;
                    }
                    c.prey = null;
                    float side = (c.slot % 2 == 0 ? 1f : -1f) * (1.5f + c.slot) * player.size;
                    var spot = pp - player.transform.forward * (3f + c.slot * 1.5f) * player.size + player.transform.right * side;
                    want = spot - me;
                    pace = Mathf.Clamp01(want.magnitude / 4f) * (want.magnitude > 15f ? 1.7f : 1.25f) * Mathf.Max(1f, player.velocity.magnitude / Mathf.Max(0.1f, c.stats.speed * c.scale));
                    return;
                }
                case FishCreature.Role.Intruder:
                {
                    var bay = game.bay;
                    if (c.leaving)
                    {
                        // Out through the mouth, then away across the bay.
                        var outside = bay.caveCentre + bay.caveOpening * (Bay.CaveOuter + 4f);
                        want = (me - bay.caveCentre).magnitude < Bay.CaveOuter + 1f ? outside - me : me - bay.caveCentre;
                        pace = 1.1f;
                        if ((me - bay.caveCentre).magnitude > GoneDistance)
                        {
                            c.role = FishCreature.Role.Wild;
                            c.leaving = false;
                            c.angryUntil = 0f;
                            c.fleeUntil = c.clock + 8f;
                            c.fleeFrom = bay.caveCentre;
                            intruder = null;
                            game.IntruderGone();
                        }
                        return;
                    }
                    // Sprinting into it scares it.
                    if (player.Sprinting && toPlayer < c.Radius + player.Radius + 0.4f) Scare(c);
                    if (c.clock < c.fleeUntil) { want = me - c.fleeFrom; pace = 0.9f; KeepInCave(c); return; }
                    if (c.clock > c.wanderUntil || (c.wanderTo - me).magnitude < 0.8f)
                    {
                        c.wanderTo = bay.caveCentre + Vector3.down * 0.8f + Random.insideUnitSphere * 2.5f;
                        c.wanderUntil = c.clock + R(1.5f, 3f);
                    }
                    want = c.wanderTo - me;
                    pace = 0.4f;
                    // Snaps at the player if it gets close.
                    if (toPlayer < c.Radius + player.Radius + 1.2f && c.stats.CanEatMeat) Attack(c, null, IntruderBite, dt);
                    return;
                }
            }

            // Wild fish.
            if (c.clock < c.fleeUntil)
            {
                want = me - c.fleeFrom;
                pace = 1.05f;
                return;
            }
            if (c.clock < c.angryUntil && !playerHidden)
            {
                Attack(c, null, PeerBite, dt);
                return;
            }
            switch (c.Kind)
            {
                case FishKind.Prey:
                {
                    // Small fish flee meat-eaters (the player, or a hungry predator) that come close.
                    if (player.stats.CanEatMeat && toPlayer < FleeDistance && !game.Dying) { want = me - pp; pace = 1f; return; }
                    foreach (var o in all)
                        if (o.Kind == FishKind.Predator && o.role == FishCreature.Role.Wild && (o.transform.position - me).magnitude < FleeDistance)
                        { want = me - o.transform.position; pace = 1f; return; }
                    break;
                }
                case FishKind.Predator:
                {
                    bool canSee = !playerHidden && c.clock >= c.lostUntil;
                    if (canSee && c.clock < c.chaseUntil) { Attack(c, null, PredatorBite, dt); return; }
                    if (canSee && c.clock >= c.restUntil && toPlayer < ChaseDistance)
                    {
                        c.chaseUntil = c.clock + ChaseTime;
                        Attack(c, null, PredatorBite, dt);
                        return;
                    }
                    if (c.chaseUntil > 0f && c.clock >= c.chaseUntil) { c.restUntil = c.clock + RestTime; c.chaseUntil = 0f; }
                    break;
                }
                case FishKind.Peer:
                case FishKind.Normal:
                {
                    // Meat-eaters hunt small prey; plant-eaters graze.
                    if (c.stats.CanEatMeat)
                    {
                        FishCreature target = null;
                        float best = 18f;
                        foreach (var o in all)
                            if (o.Kind == FishKind.Prey && o.role == FishCreature.Role.Wild && (o.transform.position - me).magnitude < best) { best = (o.transform.position - me).magnitude; target = o; }
                        if (target != null && c.clock > c.restUntil)
                        {
                            want = target.transform.position - me;
                            pace = 0.95f;
                            if ((target.transform.position - c.body.MouthPoint).magnitude < target.Radius + 0.4f * c.scale)
                            {
                                c.Bite();
                                Kill(target, false);
                                c.restUntil = c.clock + 15f;
                            }
                            return;
                        }
                    }
                    if (c.stats.CanEatPlants && c.clock > c.restUntil)
                    {
                        var f = game.food.Nearest(me, true, false, 20f);
                        if (f != null)
                        {
                            want = f.transform.position + Vector3.up * 0.6f - me;
                            pace = 0.6f;
                            if ((f.transform.position + Vector3.up * 0.6f - c.body.MouthPoint).magnitude < 0.8f * c.scale + 0.4f)
                            {
                                c.Bite();
                                game.food.Eat(f);
                                c.restUntil = c.clock + R(8f, 16f);
                            }
                            return;
                        }
                    }
                    break;
                }
            }
            // Wander: prey keep together with their school; others pick their own spots.
            if (c.clock > c.wanderUntil || (c.wanderTo - me).magnitude < 2f)
            {
                c.wanderTo = c.school >= 0 && c.Kind == FishKind.Prey ? SchoolSpot(c) : SpawnSpot(c.Kind) * 0.3f + me * 0.7f;
                c.wanderTo = game.bay.Constrain(c.wanderTo, c.Radius, c.CanEnterCave);
                c.wanderUntil = c.clock + R(4f, 9f);
            }
            want = c.wanderTo - me;
        }

        Vector3 SchoolSpot(FishCreature c)
        {
            var sum = Vector3.zero;
            int n = 0;
            foreach (var o in all) if (o.school == c.school) { sum += o.transform.position; n++; }
            var centre = n > 0 ? sum / n : c.transform.position;
            return centre + new Vector3(R(-8f, 8f), R(-2f, 2f), R(-8f, 8f));
        }

        void KeepInCave(FishCreature c)
        {
            var me = c.transform.position;
            if ((me - game.bay.caveCentre).magnitude > Bay.CaveInner - 1.5f) want = game.bay.caveCentre - me;
        }

        /// Swims at a fish (or the player, when target is null) and bites when its mouth gets there.
        void Attack(FishCreature c, FishCreature target, float damage, float dt)
        {
            var player = game.player;
            var at = target != null ? target.transform.position : player.transform.position;
            float radius = target != null ? target.Radius : player.Radius;
            want = at - c.transform.position;
            pace = 1f;
            if (c.clock < c.biteReadyAt) return;
            if ((at - c.body.MouthPoint).magnitude > radius + 0.5f * c.scale) return;
            c.Bite();
            c.biteReadyAt = c.clock + BiteWait;
            if (target != null) PlayerBitByFriend(target);
            else game.PlayerHurt(damage);
        }

        void PlayerBitByFriend(FishCreature target)
        {
            if (target.role == FishCreature.Role.Intruder) { Scare(target); return; }
            target.health -= PlayerBite * 0.5f;
            if (target.health <= 0f) Kill(target, true);
        }

        void Move(FishCreature c, float dt)
        {
            if (c == null || !all.Contains(c)) return;
            float top = c.stats.speed * Mathf.Lerp(0.8f, 1.15f, Mathf.InverseLerp(0.4f, 2.6f, c.scale));
            var target = want.sqrMagnitude > 1e-4f ? want.normalized * top * pace : Vector3.zero;
            // Keep away from the surface and the sand a little.
            var me = c.transform.position;
            if (me.y > Bay.WaterY - 1.5f * c.scale) target.y = Mathf.Min(target.y, -0.5f);
            c.velocity = Vector3.Lerp(c.velocity, target, 1f - Mathf.Exp(-2.5f * dt));
            var pos = game.bay.Constrain(me + c.velocity * dt, c.Radius, c.CanEnterCave);
            c.transform.position = pos;
            if (c.velocity.sqrMagnitude > 0.05f)
            {
                var flat = c.velocity;
                flat.y *= 0.6f;
                c.transform.rotation = Quaternion.RotateTowards(c.transform.rotation, Quaternion.LookRotation(flat.normalized, Vector3.up), c.stats.turn * 1.2f * dt);
            }
            c.body.swim = Mathf.Clamp01(c.velocity.magnitude / Mathf.Max(0.1f, top));
            c.body.Tick(dt);
            c.body.Animate(c.clock);
        }

        /// Bodies push each other apart (lighter ones more), and the player too.
        void Separate()
        {
            var player = game.player;
            for (int i = 0; i < all.Count; i++)
            {
                var a = all[i];
                for (int j = i + 1; j < all.Count; j++)
                {
                    var b = all[j];
                    var d = b.transform.position - a.transform.position;
                    float min = a.Radius + b.Radius;
                    float m = d.magnitude;
                    if (m >= min || m < 1e-4f) continue;
                    var push = d / m * (min - m);
                    float wa = b.scale / (a.scale + b.scale);
                    a.transform.position -= push * wa;
                    b.transform.position += push * (1f - wa);
                }
                var dp = player.transform.position - a.transform.position;
                float pmin = a.Radius + player.Radius;
                float pm = dp.magnitude;
                if (pm < pmin && pm > 1e-4f)
                {
                    var push = dp / pm * (pmin - pm);
                    float w = player.size / (a.scale + player.size);
                    a.transform.position -= push * w;
                    player.transform.position = game.bay.ConstrainOwn(player.transform.position + push * (1f - w), player.Radius);
                }
            }
        }
    }
}

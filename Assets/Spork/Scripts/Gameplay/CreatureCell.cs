using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.Gameplay
{
    /// Damage rules shared by the player and the other creatures.
    public static class Combat
    {
        /// How much a bite from this cell hurts, before size.
        public static float BiteDamage(CellStats s) => 14f + s.bite * 16f;

        /// Biting into a spike: the bite does nothing and the biter takes this much.
        public const float SpikeDamage = 22f;

        public static bool EatsMeat(PartDef d) => d.diet == Diet.Carnivore || d.diet == Diet.Omnivore;
        public static bool EatsPlants(PartDef d) => d.diet == Diet.Herbivore || d.diet == Diet.Omnivore;

        public static float HealthFor(float scale) => 60f * Mathf.Max(0.3f, scale * scale);

        /// How hard two cells bounce apart when their snapper jaws hit each other.
        public const float JawBounce = 7f;

        /// How close two jaws must be to count as touching (times each cell's size): next to nothing.
        public const float JawTouch = 0.04f;

        /// How far apart two flat lines are at their closest.
        static float LineGap(Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1)
        {
            float To(Vector3 p, Vector3 s, Vector3 e)
            {
                var d = e - s;
                return (s + d * (d.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - s, d) / d.sqrMagnitude) : 0f) - p).magnitude;
            }
            float Side(Vector3 p, Vector3 s, Vector3 e) => (e.x - s.x) * (p.z - s.z) - (e.z - s.z) * (p.x - s.x);
            if (Side(a0, b0, b1) * Side(a1, b0, b1) < 0f && Side(b0, a0, a1) * Side(b1, a0, a1) < 0f) return 0f;
            return Mathf.Min(Mathf.Min(To(a0, b0, b1), To(a1, b0, b1)), Mathf.Min(To(b0, a0, a1), To(b1, a0, a1)));
        }

        /// Whether a snapper jaw on one cell touches a snapper jaw on the other, as they are drawn: jaw meets jaw, so nobody bites.
        public static bool JawsClash(CellBody a, CellBody b, out Vector3 at)
        {
            at = default;
            if (!a.HasJaw || !b.HasJaw) return false;
            float apart = JawTouch * (a.transform.lossyScale.x + b.transform.lossyScale.x) + a.ArmReach + b.ArmReach;
            if ((a.transform.position - b.transform.position).sqrMagnitude > apart * apart) return false;
            foreach (var (da, a0, a1, ta, ra) in a.Jaws())
            {
                foreach (var (db, b0, b1, tb, rb) in b.Jaws())
                {
                    float touch = JawTouch * (a.transform.lossyScale.x + b.transform.lossyScale.x);
                    if (LineGap(a0, a1, b0, b1) > ra + rb + touch) continue;
                    at = (ta + tb) * 0.5f;
                    a.MouthAct(da, ta);
                    b.MouthAct(db, tb);
                    return true;
                }
            }
            return false;
        }
    }

    /// One of the designer's creatures swimming in the pool. It wanders, grazes or hunts depending on its mouths,
    /// runs from bigger meat-eaters, bites with its mouths and hurts whoever bites its spikes.
    [RequireComponent(typeof(CellBody))]
    public class CreatureCell : MonoBehaviour
    {
        public CreatureEntry entry;
        /// One of the player's own kind: it looks like the player, swims about on its own, and never fights the player either way.
        public bool kin;
        public CellBody body;
        public CellStats stats;
        public float health, maxHealth;
        public Vector3 velocity;

        /// Hunters notice the player this close (times the player's size) and give up once the player gets this far away.
        /// Big ones look a bit farther.
        public const float NoticeRange = 8f, GiveUpRange = 13f, BigNoticeRange = 16f, BigGiveUpRange = 24f;

        float Notice => entry.size == CreatureSize.Big ? BigNoticeRange : NoticeRange;
        float GiveUp => entry.size == CreatureSize.Big ? BigGiveUpRange : GiveUpRange;

        Vector3 wanderTo;
        bool chasing;
        float wanderUntil, biteReady, fleeUntil, hurtFlash;
        /// Where whatever last hurt it was (it runs from there).
        Vector3 fleeFrom;

        /// Meat-eaters sometimes hunt other cells: every few seconds there's this chance one picks a cell nearby (not its
        /// own kind, and not much bigger than itself) and chases it for up to HuntTime seconds.
        public const float HuntChance = 0.35f, HuntRollGap = 4f, HuntTime = 9f, HuntBiggest = 1.4f;
        /// The cell this one is hunting now (null when it isn't).
        public CreatureCell huntTarget;
        public float huntUntil, nextHuntRoll;
        public float HuntRange => Notice * 1.2f * Mathf.Max(1f, Scale);

        /// Every few seconds, maybe picks another cell to hunt.
        void MaybeStartHunt(CellStageGame game)
        {
            if (Time.time < nextHuntRoll) return;
            nextHuntRoll = Time.time + HuntRollGap * Random.Range(0.6f, 1.4f);
            if (Random.value > HuntChance) return;
            huntTarget = PickPrey(game);
            if (huntTarget != null) huntUntil = Time.time + HuntTime;
        }

        /// The nearest other cell this one could hunt, or null.
        public CreatureCell PickPrey(CellStageGame game)
        {
            if (game.creatures == null || !stats.CanEatMeat || kin) return null;
            CreatureCell best = null;
            float bestD = HuntRange;
            foreach (var c in game.creatures.creatures)
            {
                if (c == null || c == this || !c.Alive || c.entry == entry || c.Scale > Scale * HuntBiggest) continue;
                float d = (c.transform.position - transform.position).magnitude;
                if (d < bestD) { bestD = d; best = c; }
            }
            return best;
        }

        bool Hunting => huntTarget != null && huntTarget.Alive && Time.time < huntUntil
                        && (huntTarget.transform.position - transform.position).magnitude < HuntRange * 1.6f;

        /// Bites the hunted cell when a meat mouth touches it. Jaw meets jaw: both bounce. Biting a spike hurts the biter.
        void BiteHunted(CellStageGame game)
        {
            var t = huntTarget;
            if (t == null || Time.time < biteReady) return;
            if (!Jumping && !t.Jumping && Combat.JawsClash(body, t.body, out _))
            {
                biteReady = Time.time + 0.9f;
                Bounce(t.transform.position, Combat.JawBounce);
                t.Bounce(transform.position, Combat.JawBounce);
                return;
            }
            foreach (var (def, tip, reach) in body.MouthTips())
            {
                if (!Combat.EatsMeat(def)) continue;
                if (t.body.SpikeAt(tip, reach))
                {
                    biteReady = Time.time + 0.9f;
                    body.MouthAct(def, tip);
                    Spiked(Combat.SpikeDamage, t.transform.position);
                    huntTarget = null;
                    return;
                }
                if (!t.body.Contains(tip, reach)) continue;
                biteReady = Time.time + 0.9f;
                body.MouthAct(def, tip);
                t.Hurt(Combat.BiteDamage(stats) * Mathf.Clamp(Scale / Mathf.Max(0.01f, t.Scale), 0.4f, 3f), transform.position);
                if (!t.Alive) huntTarget = null;
                return;
            }
        }

        /// Knocked straight back from a spot (jaw against jaw), without being hurt.
        public void Bounce(Vector3 from, float strength)
        {
            var away = transform.position - from;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = -transform.forward;
            velocity = away.normalized * strength * (entry.size == CreatureSize.Big ? BigSpikeJump : 1f);
            jumpUntil = Time.time + JumpTime;
        }

        public float Scale => transform.localScale.x;
        /// The fastest any creature swims, as a share of the player's top speed (so the player is always a little faster).
        public const float MaxShareOfPlayer = 0.9f;
        public float Mass => Scale * Scale;
        public bool Alive => health > 0f;

        /// How much big cells wiggle compared with everyone else.
        public const float BigWiggle = 0.35f;

        public void Init(CreatureEntry e, float playerScale)
        {
            entry = e;
            body = GetComponent<CellBody>();
            body.Build(e.design);
            // Big cells are heavy: their bodies sway much less as they swim.
            body.wiggleAmount = e.size == CreatureSize.Big ? BigWiggle : 1f;
            stats = CellStats.From(e.design);
            Resize(playerScale);
            health = maxHealth;
            transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        }

        /// Keeps the creature its chosen size compared to the player, who grows in each zone.
        public void Resize(float playerScale)
        {
            float s = CreatureLibrary.Scale(entry.size) * playerScale;
            float frac = maxHealth > 0f ? health / maxHealth : 1f;
            transform.localScale = Vector3.one * s;
            maxHealth = Combat.HealthFor(CreatureLibrary.Scale(entry.size));
            health = maxHealth * frac;
        }

        /// How fast a spiked creature jumps back (big cells, being heavy, jump less far) and how long it flies before it swims again.
        public const float SpikeJump = 9f, BigSpikeJump = 0.55f, JumpTime = 0.4f;
        float jumpUntil;
        public bool Jumping => Time.time < jumpUntil;

        /// Hit a spike: it hurts, and the creature jumps straight back, away from what spiked it.
        public void Spiked(float amount, Vector3 from)
        {
            Hurt(amount, from);
            if (!Alive) return;
            var away = transform.position - from;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = -transform.forward;
            velocity = away.normalized * SpikeJump * (entry.size == CreatureSize.Big ? BigSpikeJump : 1f);
            jumpUntil = Time.time + JumpTime;
        }

        public void Hurt(float amount, Vector3 from)
        {
            if (!Alive) return;
            health -= amount;
            hurtFlash = 0.25f;
            body.Jolt(Time.time);
            CellStageGame.Instance?.sounds?.Hurt(entry.size == CreatureSize.Big, transform.position);
            // Big cells shrug it off and keep coming; smaller ones run for a moment.
            if (entry.size != CreatureSize.Big)
            {
                fleeUntil = Time.time + 2.5f;
                fleeFrom = from;
                var away = transform.position - from;
                away.y = 0f;
                velocity += away.normalized * 2f;
            }
            if (health <= 0f) CellStageGame.Instance.CreatureDied(this);
        }

        Vector3 scaredFrom;
        float scaredUntil;

        /// True while the cell is running from something (an egg being laid).
        public bool Scared => Time.time < scaredUntil;

        /// Scares the cell: it swims away from this spot as fast as it can for a while.
        public void Scare(Vector3 from, float seconds)
        {
            scaredFrom = from;
            scaredUntil = Time.time + seconds;
        }

        /// Big cells call every so often while the player is close enough to hear.
        static readonly Vector2 CallGap = new Vector2(14f, 24f);
        const float HearRange = 40f;
        float nextCall, lastCall = -99f;

        float lastRoar = -99f;

        /// The big cell roars at the player: a growl, and faint red lines bursting out of its mouths.
        public void Roar(CellStageGame game)
        {
            lastRoar = Time.time;
            // No orca call straight after a roar.
            lastCall = Time.time;
            nextCall = Mathf.Max(nextCall, Time.time + Random.Range(CallGap.x, CallGap.y));
            if (game.sounds != null) game.sounds.Roar(transform);
            RoarLines.Make(body, transform, game.blobMaterial, Time.time);
        }

        void Call(CellStageGame game)
        {
            if (game.sounds != null && game.sounds.Call(transform))
            {
                lastCall = Time.time;
                nextCall = Time.time + Random.Range(CallGap.x, CallGap.y);
            }
            // Another big cell called recently: try again in a little while.
            else nextCall = Time.time + Random.Range(3f, 6f);
        }

        /// True while it is past the render distance (see RenderDistance): hidden, and thinking only every few frames.
        public bool far;
        float farTime;
        int farFrames;

        void Update()
        {
            if (!far) { farTime = 0f; farFrames = 0; Step(Time.deltaTime); return; }
            // Far away and unseen: think less often, catching up on the time in one go.
            farTime += Time.deltaTime;
            if (++farFrames < RenderDistance.FarThinkEvery) return;
            Step(Mathf.Min(farTime, 0.2f));
            farTime = 0f;
            farFrames = 0;
        }

        /// One frame of swimming, dt seconds long.
        public void Step(float dt)
        {
            var game = CellStageGame.Instance;
            // A scared cell keeps fleeing even while the game holds still for the egg.
            bool scared = Time.time < scaredUntil;
            if (game == null || !Alive || (game.mode != CellStageGame.Mode.Swimming && !(scared && game.mode == CellStageGame.Mode.Transition)))
            {
                body.swim = Mathf.MoveTowards(body.swim, 0f, dt);
                return;
            }

            var player = game.player;
            var toPlayer = player.transform.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            if (entry.size == CreatureSize.Big && !kin)
            {
                if (nextCall == 0f) nextCall = Time.time + Random.Range(2f, CallGap.y);
                else if (Time.time >= nextCall && dist < HearRange) Call(game);
            }
            float ratio = Scale / Mathf.Max(0.01f, player.transform.localScale.x);
            bool hunter = stats.CanEatMeat && ratio >= 0.6f;
            bool prey = player.stats.CanEatMeat && ratio < 0.75f;

            // Decide where to go. A hunter already chasing keeps going a bit farther before giving up.
            bool wasChasing = chasing;
            chasing = false;
            Vector3 dir;
            float pace = 0.55f;
            // The player's own kind just swims about the pool, wherever it likes.
            if (scared)
            {
                dir = transform.position - scaredFrom;
                dir.y = 0f;
                dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : transform.forward;
                pace = 1f;
            }
            else if (kin) dir = Wander();
            else if (prey && dist < 9f * player.transform.localScale.x)
            {
                dir = -toPlayer.normalized;
                pace = 1f;
            }
            else if (Time.time < fleeUntil)
            {
                // Just hurt: run from whatever did it (the player or another cell).
                dir = transform.position - fleeFrom;
                dir.y = 0f;
                dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : -toPlayer.normalized;
                pace = 1f;
            }
            else if (hunter && Time.time >= game.safeUntil
                     && dist < (wasChasing ? GiveUp : Notice) * player.transform.localScale.x)
            {
                chasing = true;
                dir = toPlayer.normalized;
                pace = 0.9f;
                // A big cell roars as it starts the chase.
                if (!wasChasing && entry.size == CreatureSize.Big && Time.time - lastRoar > 3f) Roar(game);
            }
            else if (stats.CanEatMeat)
            {
                // Not after the player: maybe hunting another cell.
                if (!Hunting) { huntTarget = null; MaybeStartHunt(game); }
                if (Hunting)
                {
                    dir = huntTarget.transform.position - transform.position;
                    dir.y = 0f;
                    dir = dir.normalized;
                    pace = 0.85f;
                }
                else if (NearestFood(game, 12f * Mathf.Max(1f, Scale), out var meatFood))
                {
                    dir = (meatFood - transform.position).normalized;
                    pace = 0.7f;
                }
                else dir = Wander();
            }
            else if (NearestFood(game, 12f * Mathf.Max(1f, Scale), out var food))
            {
                dir = (food - transform.position).normalized;
                pace = 0.7f;
            }
            else dir = Wander();
            dir.y = 0f;
            if (game.obstacles != null) dir = game.obstacles.Steer(transform.position, dir, body.Radius * Scale * 0.8f);

            // Swim: a little slower than the player with the same parts, and never faster than a bit under the player's
            // own top speed, whatever its parts, so the player can always get away.
            float speed = Mathf.Min(stats.speed * 0.8f, player.stats.speed * MaxShareOfPlayer) * pace;
            // Just spiked: it flies back and slows down by itself, still facing the way it was going.
            bool jumping = Time.time < jumpUntil;
            if (jumping) velocity = Vector3.Lerp(velocity, Vector3.zero, 1f - Mathf.Exp(-3f * dt));
            else velocity = Vector3.Lerp(velocity, dir * speed, 1f - Mathf.Exp(-2.5f * dt));
            // Currents carry the cell along on top of its own swimming.
            var pos = transform.position + (velocity + (game.currents != null ? game.currents.Flow(transform.position) : Vector3.zero)) * dt;
            pos.y = 0f;
            if (pos.magnitude > PlayerCell.ArenaRadius) pos = pos.normalized * PlayerCell.ArenaRadius;
            transform.position = pos;
            if (!jumping && velocity.sqrMagnitude > 0.02f)
                transform.rotation = CellStats.Turn(transform.rotation, velocity, stats.turn, dt);
            body.swim = Mathf.Clamp01(velocity.magnitude / Mathf.Max(0.1f, stats.speed));

            if (!kin && game.mode == CellStageGame.Mode.Swimming)
            {
                EatFood(game);
                BitePlayer(game, player, ratio);
                if (Hunting) BiteHunted(game);
            }
            if (stats.toxin > 0f && game.poison != null) game.poison.Leak(this, body, body.swim);

            if (hurtFlash > 0f) hurtFlash -= dt;
        }

        /// Heads for a random spot in the pool, picking a new one every few seconds or on getting there.
        Vector3 Wander()
        {
            if (Time.time > wanderUntil || (wanderTo - transform.position).sqrMagnitude < 1f)
            {
                var c = Random.insideUnitCircle * (PlayerCell.ArenaRadius - 4f);
                wanderTo = new Vector3(c.x, 0f, c.y);
                wanderUntil = Time.time + Random.Range(4f, 9f);
            }
            return (wanderTo - transform.position).normalized;
        }

        /// The food close by (only for a moment: the next cell uses the same list).
        static readonly List<FoodItem> close = new List<FoodItem>();

        bool NearestFood(CellStageGame game, float range, out Vector3 at)
        {
            at = default;
            if (game.food == null || stats.diet == Diet.None) return false;
            float best = range * range;
            bool found = false;
            foreach (var f in game.food.Near(transform.position, range, close))
            {
                if (f.eaten || !f.gameObject.activeSelf) continue;
                if (f.kind == FoodKind.Plant ? !stats.CanEatPlants : !stats.CanEatMeat) continue;
                float d = (f.transform.position - transform.position).sqrMagnitude;
                if (d < best)
                {
                    best = d;
                    at = f.transform.position;
                    found = true;
                }
            }
            return found;
        }

        void EatFood(CellStageGame game)
        {
            if (game.food == null) return;
            foreach (var (def, tip, reach) in body.MouthTips())
            {
                foreach (var f in game.food.Near(tip, reach, close))
                {
                    if (f.eaten || !f.gameObject.activeSelf) continue;
                    if (f.kind == FoodKind.Plant ? !Combat.EatsPlants(def) : !Combat.EatsMeat(def)) continue;
                    var m = f.transform.position - tip;
                    m.y = 0f;
                    if (m.magnitude > f.Radius + reach) continue;
                    body.MouthAct(def, tip);
                    f.Eat(transform);
                }
            }
        }

        /// The player's jaw hit this cell's jaw: both bounce backwards and nobody is bitten.
        public void JawBounced(PlayerCell player)
        {
            var away = transform.position - player.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = -transform.forward;
            velocity = away.normalized * Combat.JawBounce * (entry.size == CreatureSize.Big ? BigSpikeJump : 1f);
            jumpUntil = Time.time + JumpTime;
            biteReady = Time.time + 0.9f;
            player.Bumped(transform.position, Combat.JawBounce);
            CellStageGame.Instance?.sounds?.Hurt(false, (transform.position + player.transform.position) * 0.5f);
        }

        void BitePlayer(CellStageGame game, PlayerCell player, float ratio)
        {
            // Too far away for any of it.
            float reachOut = body.ArmReach + player.body.Outside + 1f;
            if ((player.transform.position - transform.position).sqrMagnitude > reachOut * reachOut) return;
            if (!Jumping && Combat.JawsClash(body, player.body, out _))
            {
                JawBounced(player);
                return;
            }
            if (Time.time < biteReady || !stats.CanEatMeat) return;
            foreach (var (def, tip, reach) in body.MouthTips())
            {
                if (!Combat.EatsMeat(def)) continue;
                // Spikes beat mouths: biting a spike does nothing to the player and hurts the biter.
                if (player.body.SpikeAt(tip, reach))
                {
                    biteReady = Time.time + 0.9f;
                    body.MouthAct(def, tip);
                    Spiked(Combat.SpikeDamage, player.transform.position);
                    // The spike sticks in: the player is knocked back too.
                    player.Bumped(transform.position);
                    return;
                }
                if (!player.body.Contains(tip, reach)) continue;
                biteReady = Time.time + 0.9f;
                body.MouthAct(def, tip);
                player.Hurt(Combat.BiteDamage(stats) * Mathf.Clamp(ratio, 0.4f, 3f), transform.position);
                return;
            }
        }
    }

    /// Keeps the designer's creatures swimming: spawns each design (more of the small ones), brings dead ones back
    /// after a while away from the player, resizes them when the player grows, and keeps bodies from overlapping.
    public class CreatureSpawner : MonoBehaviour
    {
        public readonly List<CreatureCell> creatures = new List<CreatureCell>();
        readonly List<(CreatureEntry entry, float at)> waiting = new List<(CreatureEntry, float)>();

        CellStageGame game;

        public void Init(CellStageGame g)
        {
            game = g;
            Rebuild();
        }

        /// Throws away every creature and spawns the saved designs again.
        public void Rebuild()
        {
            foreach (var c in creatures) if (c != null) CellAssets.Kill(c.gameObject);
            creatures.Clear();
            waiting.Clear();
            foreach (var e in CreatureLibrary.All)
            {
                if (e.zone != game.zone) continue; // each level of the pool has its own creatures
                int n = CreatureLibrary.SpawnCount(e.size);
                for (int i = 0; i < n; i++)
                    // Big cells start spread evenly round the edge of the pool, on opposite sides from each other.
                    Spawn(e, e.size == CreatureSize.Big ? EdgeSpot(i * 360f / n + 90f) : (Vector3?)null);
            }
            SpawnKin();
            Greet();
        }

        /// How many cells are always kept somewhere near the player, how many are in sight at the start, and how often it checks.
        public const int Company = 12, InSight = 5;
        public const float CompanyGap = 0.5f;
        float nextCompany;

        static bool Roams(CreatureCell c) => c != null && !c.kin && c.entry.size != CreatureSize.Big;

        /// The first thing you see in a new pool is life: a few cells in sight (ones that don't hunt, if there are any).
        void Greet()
        {
            if (game.player == null) return;
            var roamers = creatures.FindAll(Roams);
            // (The screen is wider than it is tall, so they stand in a flat ring. Steady order: the ones that don't eat meat first.)
            var order = roamers.FindAll(c => !c.stats.CanEatMeat);
            order.AddRange(roamers.FindAll(c => c.stats.CanEatMeat));
            int step = Mathf.Max(1, order.FindAll(c => !c.stats.CanEatMeat).Count / InSight);
            for (int i = 0; i < InSight && i * step < order.Count; i++)
            {
                float a = (i + Random.Range(0.2f, 0.8f)) / InSight * Mathf.PI * 2f;
                order[i * step].transform.position = Inside(game.player.transform.position + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a) * 0.6f) * Random.Range(13f, 16f));
            }
        }

        static Vector3 Inside(Vector3 p) => new Vector3(p.x, 0f, p.z).normalized * Mathf.Min(new Vector2(p.x, p.z).magnitude, PlayerCell.ArenaRadius - 3f);

        /// Keeps the player company: when few cells are about, one from far away turns up just out of sight, mostly the
        /// way the player is heading. True if one was brought.
        public bool KeepCompany()
        {
            if (game.player == null) return false;
            var at = game.player.transform.position;
            float edge = (game.cam != null ? game.cam.ViewReach : 25f) + 3f, near = edge + 16f;
            int about = 0;
            CreatureCell far = null;
            float farthest = Mathf.Max(RenderDistance.Distance, near + 10f);
            foreach (var c in creatures)
            {
                if (!Roams(c)) continue;
                float d = (c.transform.position - at).magnitude;
                if (d < near) about++;
                else if (d > farthest) { farthest = d; far = c; }
            }
            if (about >= Company || far == null) return false;
            var going = game.player.Velocity;
            float heading = going.sqrMagnitude > 0.5f ? Mathf.Atan2(going.x, going.z) * Mathf.Rad2Deg : Random.Range(0f, 360f);
            for (int tries = 0; tries < 12; tries++)
            {
                float a = (heading + Random.Range(-1f, 1f) * (50f + tries * 11f)) * Mathf.Deg2Rad;
                var p = at + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * Random.Range(edge, edge + 10f);
                if (p.magnitude > PlayerCell.ArenaRadius - 3f) continue;
                far.transform.position = p;
                far.velocity = Vector3.zero;
                return true;
            }
            return false;
        }

        /// How many of the player's own kind swim in the pool.
        public const int KinCount = 4;

        /// The player's own kind now in the pool.
        public IEnumerable<CreatureCell> Kin => creatures.FindAll(c => c != null && c.kin);

        /// Spawns the player's own kind, scattered at random round the pool, each looking just like the player's cell.
        void SpawnKin()
        {
            if (game.design == null) return;
            var e = KinEntry();
            for (int i = 0; i < KinCount; i++) Spawn(e, FarSpot()).kin = true;
        }

        CreatureEntry KinEntry() => new CreatureEntry { design = game.design.Clone(), size = CreatureSize.Normal, zone = game.zone };

        /// The player changed their cell: their kind change to match, staying where they are.
        public void UpdateKin()
        {
            var e = KinEntry();
            foreach (var old in Kin)
            {
                var at = old.transform.position;
                var facing = old.transform.rotation;
                creatures.Remove(old);
                CellAssets.Kill(old.gameObject);
                var c = Spawn(e, at);
                c.kin = true;
                c.transform.rotation = facing;
            }
        }

        /// A point near the edge of the pool, at an angle (0 = +Z).
        static Vector3 EdgeSpot(float angle)
        {
            float a = angle * Mathf.Deg2Rad, r = PlayerCell.ArenaRadius * 0.8f;
            return new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
        }

        /// Where a big cell comes back: near the edge, on the far side from the player.
        Vector3 FarEdgeSpot()
        {
            var p = game.player != null ? game.player.transform.position : Vector3.zero;
            float away = Mathf.Atan2(-p.x, -p.z) * Mathf.Rad2Deg;
            return EdgeSpot(away + Random.Range(-50f, 50f));
        }

        public CreatureCell Spawn(CreatureEntry e, Vector3? at = null)
        {
            var go = new GameObject(e.design.name);
            go.transform.SetParent(transform, false);
            go.AddComponent<CellBody>();
            var c = go.AddComponent<CreatureCell>();
            go.transform.position = at ?? FarSpot();
            c.Init(e, PlayerScale);
            creatures.Add(c);
            return c;
        }

        float PlayerScale => game.player != null ? game.player.transform.localScale.x : 1f;

        Vector3 FarSpot()
        {
            for (int tries = 0; tries < 30; tries++)
            {
                var c = Random.insideUnitCircle * (PlayerCell.ArenaRadius - 3f);
                var p = new Vector3(c.x, 0f, c.y);
                if (game.player == null || (p - game.player.transform.position).magnitude > 16f) return p;
            }
            return -game.player.transform.position.normalized * (PlayerCell.ArenaRadius - 3f);
        }

        /// Moves one of the player's own kind somewhere else, well away from a spot (they're never removed, just moved).
        public void MoveAway(CreatureCell c, Vector3 from, float clear)
        {
            for (int tries = 0; tries < 40; tries++)
            {
                var r = Random.insideUnitCircle * (PlayerCell.ArenaRadius - 3f);
                var p = new Vector3(r.x, 0f, r.y);
                if ((p - from).magnitude < clear + 4f) continue;
                c.transform.position = p;
                return;
            }
        }

        public void Remove(CreatureCell c, float respawnAfter = 25f)
        {
            creatures.Remove(c);
            if (!c.kin) waiting.Add((c.entry, Time.time + respawnAfter));
            CellAssets.Kill(c.gameObject);
        }


        void Update()
        {
            if (game == null) return;
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                if (Time.time < waiting[i].at) continue;
                var e = waiting[i].entry;
                Spawn(e, e.size == CreatureSize.Big ? FarEdgeSpot() : (Vector3?)null);
                waiting.RemoveAt(i);
            }
            if (game.mode != CellStageGame.Mode.Swimming) return;

            if (Time.time >= nextCompany) { nextCompany = Time.time + CompanyGap; KeepCompany(); }

            // Bodies push apart; the heavier one moves less.
            var player = game.player;
            float me = player.transform.localScale.x;
            // (Where they all are and how big, written down first: asking for it again for every two of them takes far longer.)
            bodies.Clear();
            foreach (var c in creatures) bodies.Add(Spot(c));
            for (int i = 0; i < creatures.Count; i++)
            {
                var a = creatures[i];
                if (Separate(a.transform, a.body, a.Mass, player.transform, player.body, me * me)) bodies[i] = Spot(a);
                for (int j = i + 1; j < creatures.Count; j++)
                {
                    Vector3 p = bodies[i], q = bodies[j];
                    float x = p.x - q.x, z = p.y - q.y, both = p.z + q.z;
                    if (x * x + z * z > both * both) continue;
                    var b = creatures[j];
                    if (!Separate(a.transform, a.body, a.Mass, b.transform, b.body, b.Mass)) continue;
                    bodies[i] = Spot(a);
                    bodies[j] = Spot(b);
                }
            }
        }

        readonly List<Vector3> bodies = new List<Vector3>();
        /// Where a cell is on the water (x and y) and how far out its body goes (z).
        static Vector3 Spot(CreatureCell c)
        {
            var p = c.transform.position;
            return new Vector3(p.x, p.z, (c.body.W + c.body.L) * c.Scale);
        }

        /// How deep two soft bodies press into each other before they are pushed apart: they touch at this share of their edges.
        public const float BodySoft = 0.92f;

        /// True if it pushed them apart.
        static bool Separate(Transform a, CellBody ab, float am, Transform b, CellBody bb, float bm)
        {
            var d = b.position - a.position;
            d.y = 0f;
            float gap = d.magnitude;
            if (gap > (ab.W + ab.L) * a.localScale.x + (bb.W + bb.L) * b.localScale.x) return false;
            // Their real outlines on the side facing each other, so a long thin cell isn't pushed by water beside it.
            float need = (ab.EdgeToward(d) + bb.EdgeToward(-d)) * BodySoft;
            if (gap >= need || gap < 1e-4f) return false;
            var push = d / gap * (need - gap);
            float share = bm / (am + bm);
            a.position -= push * share;
            b.position += push * (1f - share);
            return true;
        }
    }
}

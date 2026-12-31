using Spork.Cell;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spork.Gameplay
{
    /// Swims the player's cell: WASD or arrow keys (relative to the camera), or click / hold the left mouse button
    /// to swim toward the cursor. Space dashes when the cell has a pulse jet. Eats food it touches if its mouth allows.
    [RequireComponent(typeof(CellBody))]
    public class PlayerCell : MonoBehaviour
    {
        public const float ArenaRadius = 130f;

        public CellBody body;
        public CellStats stats;
        public float health = 100f, maxHealth = 100f;
        public const float HitShare = 0.25f;
        float lastHurt = -99f, biteReady;

        Vector3 velocity;
        /// How fast the player is swimming (obstacles they shove change it).
        public Vector3 Velocity { get => velocity; set => velocity = value; }
        Vector3? clickTarget;
        float dashReady, hintReady;
        int lastStroke;
        /// The "touch food with your mouth" tip shows once, then again only after the cell editor is closed.
        bool mouthTipShown;

        public void Apply(CellDesign d)
        {
            if (body == null) body = GetComponent<CellBody>();
            body.Build(d);
            mouthTipShown = false;
            stats = CellStats.From(d);
        }

        static bool RayToWater(Camera cam, Vector2 screen, out Vector3 point)
        {
            var ray = cam.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, Vector3.zero);
            if (plane.Raycast(ray, out float d))
            {
                point = ray.GetPoint(d);
                return true;
            }
            point = default;
            return false;
        }

        void Update() => Step(Time.deltaTime);

        /// One frame of swimming, dt seconds long.
        public void Step(float dt)
        {
            var game = CellStageGame.Instance;
            // Paused: nothing moves, and no key counts (a dash pressed now would fire on Resume).
            if (game != null && game.Paused) return;
            if (game == null || game.mode != CellStageGame.Mode.Swimming || game.cam == null || game.cam.Cam == null)
            {
                velocity = Vector3.zero;
                body.swim = Mathf.MoveTowards(body.swim, 0f, dt);
                return;
            }

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var camT = game.cam.Cam.transform;
            // "Up the screen" on the water. Works for a camera looking straight down (where forward points into the water)
            // as well as an angled one.
            var fwd = Vector3.ProjectOnPlane(camT.forward + camT.up, Vector3.up).normalized;
            var right = Vector3.ProjectOnPlane(camT.right, Vector3.up).normalized;

            Vector2 keys = Vector2.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) keys.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) keys.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) keys.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) keys.x -= 1f;
            }

            Vector3 dir = Vector3.zero;
            bool holding = mouse != null && mouse.leftButton.isPressed;
            if (keys != Vector2.zero)
            {
                dir = (right * keys.x + fwd * keys.y).normalized;
                clickTarget = null;
            }
            else
            {
                if (holding && !game.PointerOverUI && RayToWater(game.cam.Cam, mouse.position.ReadValue(), out var p))
                    clickTarget = p;
                if (clickTarget.HasValue)
                {
                    var to = clickTarget.Value - transform.position;
                    to.y = 0f;
                    if (to.magnitude < 0.35f && !holding) clickTarget = null;
                    else if (to.magnitude > 0.2f) dir = to.normalized;
                }
            }

            // One soft stroke for every wag of the flagellum while actively swimming. Slowing down or drifting, the tail
            // still wags: each wag is then a slower, muffled stroke.
            if (body.strokes != lastStroke)
            {
                lastStroke = body.strokes;
                if (game.sounds != null)
                {
                    if (dir != Vector3.zero) game.sounds.Swim();
                    else if (body.design != null && body.design.parts.Exists(x => x.id == "flagellum")) game.sounds.SwimSlow();
                }
            }

            var desired = dir * stats.speed;
            velocity = Vector3.Lerp(velocity, desired, 1f - Mathf.Exp(-(dir == Vector3.zero ? 2f : 3.5f) * dt));

            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                if (stats.dash <= 0f) Hint("Add a Pulse jet in the cell editor to dash.");
                else if (Time.time >= dashReady)
                {
                    velocity += transform.forward * stats.speed * (1.6f + 0.8f * stats.dash);
                    dashReady = Time.time + 1.2f;
                }
            }

            // Currents carry the cell along on top of its own swimming.
            var pos = transform.position + (velocity + (game.currents != null ? game.currents.Flow(transform.position) : Vector3.zero)) * dt;
            pos.y = 0f;
            if (pos.magnitude > ArenaRadius)
            {
                pos = pos.normalized * ArenaRadius;
                velocity = Vector3.ProjectOnPlane(velocity, pos.normalized);
            }
            transform.position = pos;

            if (velocity.sqrMagnitude > 0.04f)
                transform.rotation = CellStats.Turn(transform.rotation, velocity, stats.turn, dt);

            body.swim = Mathf.Clamp01(velocity.magnitude / Mathf.Max(0.1f, stats.speed));
            TryEat(game);
            Shove(game);
            BiteCreatures(game);
            // A toxin gland leaves a poison trail behind a swimming cell.
            if (stats.toxin > 0f && game.poison != null) game.poison.Leak(this, body, body.swim);

            // Health only comes back by eating (see CellStageGame.Gain).
            game.hud.SetHealth(health / maxHealth);
        }

        public void Hurt(float amount, Vector3 from)
        {
            var game = CellStageGame.Instance;
            if (health <= 0f || game == null || game.mode != CellStageGame.Mode.Swimming) return;
            // Whatever hits the player (a bite, a spike, toxin, spark), it takes a quarter of the health bar: four hits and the cell is eaten. (Eight on Easy, two on Hard.)
            health -= maxHealth * HitShare * Spork.Menu.GameSettings.Hurts;
            lastHurt = Time.time;
            body.Jolt(Time.time);
            var away = transform.position - from;
            away.y = 0f;
            velocity += away.normalized * 3f;
            game.hud.Hurt();
            game.sounds?.Hurt(false, transform.position);
            game.hud.SetHealth(Mathf.Max(0f, health) / maxHealth);
            if (health <= 0f) game.PlayerDied();
        }

        public void Heal() => health = maxHealth;

        /// Ran into something solid: lose the part of the swim that was going into it.
        /// Swimming through something thick (a snowflake): speed soaks away.
        public void Drag(float strength, float dt) => velocity *= Mathf.Exp(-strength * dt);

        /// Eating food heals a little.
        public void HealBit(float share) => health = Mathf.Min(maxHealth, health + maxHealth * share);

        public void BumpWall(Vector3 outward)
        {
            float into = Vector3.Dot(velocity, -outward);
            if (into > 0f) velocity += outward * into;
            clickTarget = null;
        }

        /// How hard the player is knocked back when their spike sticks into something.
        public const float SpikeBump = 6f;

        /// The player's spike stuck into something (a creature biting it, a bubble it popped): the player is knocked back from it.
        public void Bumped(Vector3 from, float strength = SpikeBump)
        {
            var away = transform.position - from;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = -transform.forward;
            velocity = away.normalized * strength;
            clickTarget = null;
        }

        /// Poison takes this share of the health bar each time it stings (much less than a bite).
        public const float PoisonShare = 0.1f;

        /// Stung by a poison trail: a small hit, no knock-back.
        public void Poisoned(Vector3 from)
        {
            var game = CellStageGame.Instance;
            if (health <= 0f || game == null || game.mode != CellStageGame.Mode.Swimming) return;
            health -= maxHealth * PoisonShare * Spork.Menu.GameSettings.Hurts;
            lastHurt = Time.time;
            body.Jolt(Time.time);
            game.hud.Hurt();
            game.sounds?.Hurt(false, transform.position);
            game.hud.SetHealth(Mathf.Max(0f, health) / maxHealth);
            if (health <= 0f) game.PlayerDied();
        }

        /// A meat mouth that touches a creature swallows it whole if it is at most half the cell's size, or bites it.
        void BiteCreatures(CellStageGame game)
        {
            if (game.creatures == null || Time.time < biteReady) return;
            foreach (var (def, tip, reach) in body.MouthTips())
            {
                if (!Combat.EatsMeat(def)) continue;
                foreach (var c in game.creatures.creatures)
                {
                    // The player's own kind are friends: no biting them, and their spikes don't hurt.
                    if (c == null || !c.Alive || c.kin) continue;
                    float far = body.ArmReach + c.body.Outside + 1f;
                    if ((c.transform.position - transform.position).sqrMagnitude > far * far) continue;
                    // Jaw against jaw: both bounce back and nobody is bitten.
                    if (!c.Jumping && Combat.JawsClash(body, c.body, out _))
                    {
                        biteReady = Time.time + 0.7f;
                        c.JawBounced(this);
                        return;
                    }
                    // Spikes beat mouths here too: biting a creature's spike hurts the player instead.
                    if (c.body.SpikeAt(tip, reach))
                    {
                        biteReady = Time.time + 0.7f;
                        body.MouthAct(def, tip);
                        Hurt(Combat.SpikeDamage, c.transform.position);
                        return;
                    }
                    if (!c.body.Contains(tip, reach)) continue;
                    biteReady = Time.time + 0.7f;
                    body.MouthAct(def, tip);
                    if (c.Scale <= transform.localScale.x * 0.5f)
                    {
                        game.SwallowCreature(c);
                        return;
                    }
                    c.Hurt(Combat.BiteDamage(stats), transform.position);
                    return;
                }
            }
        }

        /// Food is solid: the body pushes it out of the way, and pushing it slows the cell down a little.
        void Shove(CellStageGame game)
        {
            if (game.food == null) return;
            var bt = body.transform;
            float unit = Mathf.Max(0.01f, bt.lossyScale.x);
            foreach (var f in game.food.Near(bt.position, body.Outside, close))
            {
                if (f.eaten || !f.gameObject.activeSelf) continue;
                var local = bt.InverseTransformPoint(f.transform.position);
                float fr = f.Radius / unit, a = body.W + fr, b = body.L + fr;
                float er = Mathf.Sqrt(local.x / a * (local.x / a) + local.z / b * (local.z / b));
                if (er >= 1f || er < 1e-4f) continue;

                var surface = bt.TransformPoint(new Vector3(local.x / er, 0f, local.z / er));
                var overlap = surface - f.transform.position;
                overlap.y = 0f;
                var n = bt.TransformDirection(new Vector3(local.x / (a * a), 0f, local.z / (b * b)));
                n.y = 0f;
                n.Normalize();

                // The food takes most of the push; the cell gives way a little.
                f.transform.position += overlap * 0.75f;
                var me = transform.position - overlap * 0.25f;
                me.y = 0f;
                transform.position = me;

                // Resistance: shoving food costs some of the cell's speed, and the food drifts off.
                float into = Vector3.Dot(velocity, n);
                if (into > 0f)
                {
                    velocity -= n * into * 0.4f;
                    f.drift += n * into * 0.9f;
                }
            }
        }

        /// The food close by (only for a moment).
        readonly List<FoodItem> close = new List<FoodItem>();

        void TryEat(CellStageGame game)
        {
            if (game.food == null) return;
            foreach (var f in game.food.Near(transform.position, body.Outside, close))
            {
                if (f.eaten || !f.gameObject.activeSelf) continue;
                float foodR = f.size * 0.3f;

                // Only a mouth that touches the food, and can eat that kind, takes a bite.
                bool eaten = false;
                foreach (var (def, tip, reach) in body.MouthTips())
                {
                    bool eats = f.kind == FoodKind.Plant
                        ? def.diet == Diet.Herbivore || def.diet == Diet.Omnivore
                        : def.diet == Diet.Carnivore || def.diet == Diet.Omnivore;
                    if (!eats) continue;
                    var m = f.transform.position - tip;
                    m.y = 0f;
                    if (m.magnitude > foodR + reach) continue;
                    body.MouthAct(def, tip);
                    game.Eat(f);
                    eaten = true;
                    break;
                }
                if (eaten) continue;

                // The body bumped the food but no mouth ate it: say why.
                var d = f.transform.position - transform.position;
                d.y = 0f;
                if (d.magnitude > body.Radius * transform.localScale.x * 0.85f + foodR) continue;
                bool canEat = f.kind == FoodKind.Plant ? stats.CanEatPlants : stats.CanEatMeat;
                if (canEat)
                {
                    if (!mouthTipShown && Time.time >= hintReady)
                    {
                        mouthTipShown = true;
                        Hint("Touch food with your mouth to eat it.");
                    }
                }
                else if (f.kind == FoodKind.Plant) Hint("Your mouth can't eat seaweed. Add a Sieve mouth or Siphon in the cell editor.");
                else Hint("Your mouth can't eat meat. Add a Snapper jaw or Siphon in the cell editor.");
            }
        }

        void Hint(string text)
        {
            if (Time.time < hintReady) return;
            hintReady = Time.time + 4f;
            CellStageGame.Instance?.hud?.Toast(text);
        }
    }
}

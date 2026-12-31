using Spork.Cell;
using Spork.Fish;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spork.FishStage
{
    /// The player's fish: reads the keys and mouse, swims, and keeps inside the bay.
    /// W forward (where the camera looks, so looking down and pressing W dives), S slows and backs up, A/D sideways,
    /// Space up, Ctrl down, hold Shift to sprint (uses stamina), Q ink, left click bite, scroll to zoom.
    public class FishPlayer : MonoBehaviour
    {
        public FishBody body;
        public FishStats stats;
        public FishDesign design;
        public FishCamera cam;
        public Bay bay;

        /// The controls this step. Read from the keyboard and mouse in Update, or set by the checks.
        public Vector2 move;
        public float rise;
        public bool sprintHeld, inkPressed, bitePressed, matePressed;
        /// True while the left mouse button is held down (eating seaweed takes a held click).
        public bool clickHeld;
        /// True while the checks drive the fish (the keyboard is ignored).
        public bool scripted;

        public Vector3 velocity;
        /// How big the fish has grown (1 at the start).
        public float size = 1f;
        public float clock;

        public const float Accel = 3.2f, BackShare = 0.4f, RiseShare = 0.75f;

        /// Stamina, from 1 (full) to 0. Sprinting (Shift) uses it up; it fills again slowly when not sprinting.
        /// When it runs out the fish is tired and can't sprint until it has filled back up to TiredUntil.
        public float stamina = 1f;
        public bool tired;
        /// How much faster a sprint is, and how quickly the tail beats while sprinting.
        public const float SprintBoost = 1.7f, SprintBeat = 1.9f;
        /// Seconds of sprinting on a full bar, seconds to fill an empty bar, and the wait after sprinting before it fills.
        public const float SprintTime = 4f, RechargeTime = 10f, RechargeDelay = 0.8f, TiredUntil = 0.35f;
        /// The burst fin makes sprints faster and longer.
        public const float BurstBoost = 0.35f, BurstTime = 2f;
        float lastSprint = -99f;

        /// Health, from 1 (full) to 0. It heals slowly a few seconds after the last hurt, and a little with each bite of food.
        public float health = 1f;
        public const float Regen = 0.012f, RegenDelay = 4f, FoodHeal = 0.125f;
        public float lastHurt = -99f;

        public void Hurt(float amount)
        {
            health = Mathf.Max(0f, health - amount * Spork.Menu.GameSettings.Hurts);
            lastHurt = clock;
        }

        public void Heal(float amount = 1f) => health = Mathf.Min(1f, health + amount);

        public bool Sprinting { get; private set; }
        public float SprintSpeed => SprintBoost + (stats.dash > 0f ? BurstBoost : 0f);
        /// Plant-eaters can't bite back, so they have more stamina to get away with; meat-eaters the least.
        public const float HerbivoreStamina = 1.6f, OmnivoreStamina = 1.25f;
        public float StaminaShare => stats.diet == Diet.Herbivore ? HerbivoreStamina : stats.diet == Diet.Omnivore ? OmnivoreStamina : 1f;
        public float SprintSeconds => (SprintTime + (stats.dash > 0f ? BurstTime : 0f)) * StaminaShare;

        public float Radius => body != null ? body.Radius * size * 0.8f : 1f;
        public float MaxSpeed => stats.speed * Mathf.Lerp(1f, 1.35f, size - 1f);

        public void Apply(FishDesign d)
        {
            design = d;
            if (body == null) body = GetComponent<FishBody>();
            body.Build(d);
            stats = FishStats.From(d);
            transform.localScale = Vector3.one * size;
            if (cam != null)
            {
                cam.fishLength = body.Length * size;
                cam.sight = stats.sight;
            }
        }

        public void SetSize(float s)
        {
            size = s;
            transform.localScale = Vector3.one * size;
            if (cam != null) cam.fishLength = body.Length * size;
        }

        /// Reads the keyboard and mouse into the controls (and turns and zooms the camera with the mouse).
        public void ReadInput()
        {
            if (scripted) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            move = Vector2.zero;
            rise = 0f;
            sprintHeld = false;
            if (kb != null)
            {
                if (kb.wKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed) move.x -= 1f;
                if (kb.spaceKey.isPressed) rise += 1f;
                if (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed || kb.cKey.isPressed) rise -= 1f;
                sprintHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                inkPressed |= kb.qKey.wasPressedThisFrame;
                matePressed |= kb.eKey.wasPressedThisFrame;
            }
            if (mouse != null && cam != null && Cursor.lockState == CursorLockMode.Locked)
            {
                cam.Turn(mouse.delta.ReadValue());
                cam.Zoom(mouse.scroll.ReadValue().y);
            }
            if (mouse != null)
            {
                bitePressed |= mouse.leftButton.wasPressedThisFrame;
                clickHeld = mouse.leftButton.isPressed;
            }
        }

        /// Uses up or refills stamina for dt seconds; returns whether the fish is sprinting.
        public bool StepStamina(float dt, bool wantsToSprint)
        {
            bool sprint = wantsToSprint && !tired && stamina > 0f;
            if (sprint)
            {
                stamina = Mathf.Max(0f, stamina - dt / SprintSeconds);
                lastSprint = clock;
                if (stamina <= 0f) tired = true;
            }
            else if (clock - lastSprint >= RechargeDelay)
            {
                stamina = Mathf.Min(1f, stamina + dt / RechargeTime);
                if (tired && stamina >= TiredUntil) tired = false;
            }
            return sprint;
        }

        /// Swims for dt seconds with the current controls.
        public void Step(float dt)
        {
            clock += dt;
            if (health > 0f && clock - lastHurt > RegenDelay) Heal(Regen * dt);
            var look = cam != null ? cam.Look : transform.rotation;
            var flat = cam != null ? cam.Flat : Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, flat);
            var fwd = look * Vector3.forward;
            var wish = fwd * Mathf.Max(0f, move.y) + flat * Mathf.Min(0f, move.y) * BackShare + right * move.x * 0.8f + Vector3.up * rise * RiseShare;
            if (wish.sqrMagnitude > 1f) wish.Normalize();

            // Sprinting only counts while actually swimming somewhere.
            Sprinting = StepStamina(dt, sprintHeld && wish.sqrMagnitude > 0.04f);
            float top = MaxSpeed * (Sprinting ? SprintSpeed : 1f);
            velocity = Vector3.Lerp(velocity, wish * top, 1f - Mathf.Exp(-Accel * dt));

            var pos = transform.position + velocity * dt;
            if (bay != null)
            {
                var fixedPos = bay.ConstrainOwn(pos, Radius);
                // Bumping into something takes the speed out of that direction.
                var push = fixedPos - pos;
                if (push.sqrMagnitude > 1e-6f && Vector3.Dot(velocity, push) < 0f) velocity -= Vector3.Project(velocity, push.normalized);
                pos = fixedPos;
            }
            transform.position = pos;

            // Face where it's going; when still (or backing up), face the way the camera looks.
            var face = velocity.magnitude > 0.4f && move.y >= 0f ? velocity : (move.y < 0f ? flat : fwd);
            if (face.sqrMagnitude > 1e-4f)
            {
                var want = Quaternion.LookRotation(face.normalized, Vector3.up);
                float left = Quaternion.Angle(transform.rotation, want);
                float rate = Mathf.Min(stats.turn, Mathf.Max(30f, left * 4f));
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, rate * dt);
            }

            body.swim = Mathf.Clamp01(velocity.magnitude / Mathf.Max(0.1f, MaxSpeed)) * 0.85f + (Sprinting ? 0.15f : 0f);
            // The tail beats faster while sprinting.
            body.Tick(dt * (Sprinting ? SprintBeat : 1f));
            body.Animate(clock);
        }
    }
}

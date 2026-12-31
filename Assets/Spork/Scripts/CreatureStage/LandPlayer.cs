using Spork.Cell;
using Spork.Creature;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spork.CreatureStage
{
    /// The player's land creature: reads the keys and mouse, walks on the ground, jumps, glides with wings and sprints.
    /// W forward, S back, A/D sideways (all from where the camera looks), mouse turns, Space jumps (hold it in the air to
    /// glide with wings; big wings flap once more), hold Shift to sprint. Tab shows the pointer: then clicking the ground
    /// walks there, until W/A/S/D is pressed or Tab again.
    public class LandPlayer : MonoBehaviour
    {
        public CreatureBody body;
        public CreatureStats stats;
        public CreatureDesign design;
        public LandCamera cam;
        public Island island;
        /// Another ground than the island (a planet in the space stage), and how hard it pulls. In all other stages: none, and 1.
        public IGround ground;
        public float pull = 1f;
        float HeightAt(float x, float z) => ground != null ? ground.HeightAt(x, z) : Island.Height(x, z);

        /// The controls this step: read in ReadInput, or set by the checks.
        public Vector2 move;
        /// How many jumps it has made (for the jump sound).
        public int jumps;
        public bool jumpHeld, jumpPressed, sprintHeld, bitePressed, usePressed, useHeld;
        /// A social move key pressed (1 Sing, 2 Dance, 3 Pose), until the game uses it.
        public SocialMove movePressed;
        public bool scripted;
        /// Click-to-walk: the pointer is showing, and where the creature is walking to (if anywhere).
        public bool pointerMode;
        public Vector3? walkTo;

        public Vector3 velocity;
        public float vy;
        public bool grounded = true;
        public bool gliding, flapped;
        /// How fast it was falling when it came down just now (until the game has seen it; 0: it didn't).
        public float landed;
        /// It stays this size for the whole stage.
        public float size => 1f;
        /// How strong its brain has made it (see Brain.PowerAt): faster, a higher jump and harder hits.
        public float power = 1f;
        public float clock;

        public const float Gravity = 16f, Accel = 7f, BackShare = 0.55f, SideShare = 0.8f, TurnRate = 300f;
        /// Gliding: how fast it sinks with small wings (big wings sink slower), and how much speed it keeps going forward.
        public const float GlideSink = 2.2f, GlideCarry = 1.1f, FlapSpeed = 5.5f;
        /// How close is close enough when walking to a clicked spot.
        public const float ArriveGap = 0.7f;

        // Stamina, as in the fish stage.
        public float stamina = 1f;
        public bool tired;
        public const float SprintBoost = 1.6f, SprintTime = 4.5f, RechargeTime = 10f, RechargeDelay = 0.8f, TiredUntil = 0.35f;
        float lastSprint = -99f;
        public bool Sprinting { get; private set; }

        public float health = 1f;
        /// How full its belly is: 1 full, 0 starving (the game empties it slowly; see CreatureStageGame.StepHunger).
        public float hunger = 1f;
        public void Feed(float amount) => hunger = Mathf.Min(1f, hunger + amount);
        public const float Regen = 0.012f, RegenDelay = 4f;
        public float lastHurt = -99f;
        public void Hurt(float amount) { health = Mathf.Max(0f, health - amount * Spork.Menu.GameSettings.Hurts); lastHurt = clock; }
        public void Heal(float amount = 1f) => health = Mathf.Min(1f, health + amount);

        public float Radius => body != null ? Mathf.Max(0.3f, Mathf.Max(body.Skin.MaxWidth, body.Skin.MaxHeight) * size) : 0.5f;
        public float MaxSpeed => stats.speed * Mathf.Lerp(1f, 1.3f, power - 1f);
        /// The take-off speed of a jump (stats.jump is the height-ish number from the legs and feet).
        public float JumpSpeed => stats.jump * Mathf.Lerp(1f, 1.15f, power - 1f);
        public float GroundY => HeightAt(transform.position.x, transform.position.z);

        public void Apply(CreatureDesign d)
        {
            design = d;
            if (body == null) body = GetComponent<CreatureBody>();
            body.Build(d);
            body.groundAt = p => HeightAt(p.x, p.z);
            stats = CreatureStats.From(d);
            transform.localScale = Vector3.one * size;
            FitCamera();
        }


        void FitCamera()
        {
            if (cam == null || body == null) return;
            cam.creatureSize = Mathf.Max(body.Length, body.Height) * size;
            cam.lookHeight = body.Height * 0.6f * size;
        }

        public void ReadInput()
        {
            if (scripted) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            move = Vector2.zero;
            jumpHeld = false;
            sprintHeld = false;
            if (kb != null)
            {
                if (kb.wKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed) move.x -= 1f;
                jumpHeld = kb.spaceKey.isPressed;
                jumpPressed |= kb.spaceKey.wasPressedThisFrame;
                sprintHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                usePressed |= kb.eKey.wasPressedThisFrame;
                useHeld = kb.eKey.isPressed;
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) movePressed = SocialMove.Sing;
                if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) movePressed = SocialMove.Dance;
                if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) movePressed = SocialMove.Pose;
                if (kb.tabKey.wasPressedThisFrame) SetPointerMode(!pointerMode);
            }

            if (mouse == null || cam == null) return;
            if (pointerMode)
            {
                if (mouse.leftButton.wasPressedThisFrame && cam.GroundUnder(mouse.position.ReadValue(), out var hit)) walkTo = hit;
                cam.Zoom(mouse.scroll.ReadValue().y);
            }
            else if (Cursor.lockState == CursorLockMode.Locked)
            {
                cam.Turn(mouse.delta.ReadValue());
                cam.Zoom(mouse.scroll.ReadValue().y);
                bitePressed |= mouse.leftButton.wasPressedThisFrame;
            }
        }

        /// Tab: show the pointer to click where to walk, or hide it again to steer with the keys and mouse.
        public void SetPointerMode(bool on)
        {
            pointerMode = on;
            if (!on) walkTo = null;
            if (scripted) return;
            Cursor.lockState = on ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = on;
        }

        public bool StepStamina(float dt, bool wantsToSprint)
        {
            bool sprint = wantsToSprint && !tired && stamina > 0f;
            if (sprint)
            {
                stamina = Mathf.Max(0f, stamina - dt / SprintTime);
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

        public void Step(float dt)
        {
            clock += dt;
            if (health > 0f && hunger > 0f && clock - lastHurt > RegenDelay) Heal(Regen * dt);
            var flat = cam != null ? cam.Flat : Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, flat);
            // Steering with the keys forgets a clicked spot.
            if (move != Vector2.zero) walkTo = null;
            Vector3 wish;
            if (walkTo.HasValue)
            {
                var to = walkTo.Value - transform.position;
                to.y = 0f;
                if (to.magnitude < ArriveGap) { walkTo = null; wish = Vector3.zero; }
                else wish = to.normalized;
            }
            else
            {
                wish = flat * (move.y > 0f ? move.y : move.y * BackShare) + right * move.x * SideShare;
                if (wish.sqrMagnitude > 1f) wish.Normalize();
            }

            Sprinting = StepStamina(dt, sprintHeld && wish.sqrMagnitude > 0.04f && grounded);
            float top = MaxSpeed * (Sprinting ? SprintBoost : 1f);
            var want = wish * top;
            // In the air there's less grip: it carries on mostly as it was going.
            float grip = grounded ? Accel : Accel * 0.25f;
            velocity = Vector3.Lerp(velocity, want, 1f - Mathf.Exp(-grip * dt));
            if (gliding) velocity = Vector3.ClampMagnitude(velocity + transform.forward * GlideCarry * dt, Mathf.Max(top, MaxSpeed * 1.2f));

            // Jumping, falling and gliding.
            if (grounded)
            {
                flapped = false;
                gliding = false;
                if (jumpPressed) { vy = JumpSpeed; grounded = false; jumps++; }
            }
            else
            {
                if (jumpPressed && stats.flap > 0f && !flapped && vy < 1f) { vy = FlapSpeed; flapped = true; }
                vy -= Gravity * pull * dt;
                gliding = stats.CanGlide && jumpHeld && vy < 0f;
                if (gliding) vy = Mathf.Max(vy, -GlideSink / stats.glide);
            }
            jumpPressed = false;

            var from = transform.position;
            var to2 = from + velocity * dt;
            to2.y = from.y + vy * dt;
            var pos = ground != null ? ground.Move(from, to2, Radius * 0.6f, !grounded) : island != null ? island.Move(from, to2, Radius * 0.6f, !grounded) : to2;
            // Bumping takes the speed out of that direction.
            var blocked = new Vector3(to2.x - pos.x, 0f, to2.z - pos.z);
            if (blocked.sqrMagnitude > 1e-6f) velocity -= Vector3.Project(velocity, blocked.normalized);
            float g = HeightAt(pos.x, pos.z);
            if (grounded)
            {
                // Walking off a ledge: if the ground drops away fast, start falling instead of sticking to it.
                if (from.y - g > 0.6f) { grounded = false; vy = 0f; }
                else pos.y = g;
            }
            if (!grounded && pos.y <= g)
            {
                pos.y = g;
                grounded = true;
                landed = -vy;
                vy = 0f;
                gliding = false;
            }
            transform.position = pos;

            // Face where it's walking; standing still, keep facing as it was.
            var face = new Vector3(velocity.x, 0f, velocity.z);
            if (face.magnitude > 0.3f && (move.y >= 0f || walkTo.HasValue))
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(face.normalized, Vector3.up), TurnRate * dt);
            else if (move.y < 0f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat, Vector3.up), TurnRate * dt);

            float speed = new Vector3(velocity.x, 0f, velocity.z).magnitude;
            body.walk = grounded ? Mathf.Clamp01(speed / Mathf.Max(0.1f, MaxSpeed)) : 0f;
            body.airborne = !grounded;
            body.Tick(dt, speed / size);
            body.Animate(clock);
        }
    }
}

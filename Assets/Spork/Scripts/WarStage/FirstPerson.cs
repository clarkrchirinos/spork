using System.Collections.Generic;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Spork.WarStage
{
    /// The chief, seen from its own eyes: W/A/S/D walks, the mouse looks, Shift runs, C ducks, Space jumps (held in the air it
    /// glides, with wings). How fast it is and how high it jumps comes from its parts, as in the creature stage.
    public class FirstPerson : MonoBehaviour, IFoe
    {
        public WarStageGame game;
        public CreatureStats stats;
        /// How high its eyes are, standing.
        public float tall;

        /// The controls this step: read in ReadInput, or set by the checks.
        public Vector2 move, look;
        public bool runHeld, duckHeld, jumpPressed, jumpHeld, aimHeld, shootPressed, shootHeld, reloadPressed, usePressed, hidePressed, squadPressed, mapPressed, punchPressed, skipPressed, givePressed;
        /// Your gun is put away (H).
        public bool gunAway;

        public float yaw, pitch;
        public Vector3 velocity;
        public float vy;
        public bool grounded = true, gliding;
        /// 0 standing, 1 all the way down; 0 from the hip, 1 aiming along the gun.
        public float ducked, aimed;
        public int jumps, steps;
        /// The shot pushes the view up, and it comes down again.
        public float kick;
        public bool Running { get; private set; }
        /// 100: well. It comes back by itself when nothing has hit you for a while.
        public float health = Most, sinceHurt = 99f;
        public const float Most = 100f, HealsAfter = 6f, HealsBy = 14f;
        /// From where the last hits came, and how long ago (for the arcs on the screen).
        public readonly List<(Vector3 from, float at)> blows = new List<(Vector3, float)>();
        public float Clock => clock;
        /// The middle of its body, where others aim.
        public Vector3 Middle => transform.position + Vector3.up * (tall * Mathf.Lerp(0.62f, 0.34f, ducked));

        public Vector3 Feet => transform.position;
        float IFoe.Wide => 0.4f;
        public bool Able => game.fallen <= 0f && health > 0f;
        /// (Above 1 it runs.)
        public float Haste => Speed / TopSpeed;
        public float Low => ducked;

        /// Somebody hit you.
        public void Hurt(float damage, Vector3 from)
        {
            if (game.fallen > 0f || health <= 0f) return;
            health = Mathf.Max(0f, health - damage);
            sinceHurt = 0f;
            game.noises.Play(Noise.Youhit);
            game.look?.Impact(transform.position, 0.65f);
            kick += Mathf.Min(3f, damage * 0.12f);
            blows.RemoveAll(b => (b.from - from).magnitude < 2f || clock - b.at > 2f);
            blows.Add((from, clock));
            if (health <= 0f) game.Fallen();
        }

        public const float MouseTurn = 0.11f, MostPitch = 84f, RunBoost = 1.6f, DuckShare = 0.5f, AimShare = 0.6f, BackShare = 0.75f, Accel = 11f, Gravity = 16f;
        public const float Radius = 0.42f, DuckLow = 0.58f, Wide = 60f, AimWide = 42f, StepEvery = 1.25f;
        float walked, bob, dip, clock;

        public float Speed => new Vector2(velocity.x, velocity.z).magnitude;
        /// (A heavy gun makes it slower.)
        public float TopSpeed => Mathf.Max(2.2f, stats.speed) * game.shooting.n.Speed;
        public Quaternion Look => Quaternion.Euler(pitch - kick, yaw, 0f);
        public Vector3 Eye => transform.position + Vector3.up * (tall * Mathf.Lerp(1f, DuckLow, ducked));

        public void Init(WarStageGame g, CreatureDesign d, float height)
        {
            game = g;
            stats = CreatureStats.From(d);
            tall = Mathf.Clamp(height * 0.85f, 1.15f, 2.2f);
        }

        public void Stand(Vector3 at, float facing)
        {
            transform.position = new Vector3(at.x, game.finder.GroundY(at.x, at.z), at.z);
            yaw = facing;
            pitch = 0f;
            velocity = Vector3.zero;
            View(0f);
        }

        public void ReadInput()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            move = Vector2.zero;
            runHeld = duckHeld = jumpHeld = false;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
                runHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
                duckHeld = kb.cKey.isPressed;
                jumpHeld = kb.spaceKey.isPressed;
                jumpPressed |= kb.spaceKey.wasPressedThisFrame;
                usePressed |= kb.eKey.wasPressedThisFrame;
                reloadPressed |= kb.rKey.wasPressedThisFrame;
                hidePressed |= kb.hKey.wasPressedThisFrame;
                squadPressed |= kb.tabKey.wasPressedThisFrame;
                mapPressed |= kb.mKey.wasPressedThisFrame;
                punchPressed |= kb.vKey.wasPressedThisFrame;
                givePressed |= kb.gKey.wasPressedThisFrame;
                skipPressed |= kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
            }
            aimHeld = shootHeld = false;
            if (mouse == null || Cursor.lockState != CursorLockMode.Locked) return;
            look += mouse.delta.ReadValue();
            aimHeld = mouse.rightButton.isPressed;
            shootHeld = mouse.leftButton.isPressed;
            shootPressed |= mouse.leftButton.wasPressedThisFrame;
        }

        /// Everything let go (when the game is paused).
        public void LetGo()
        {
            move = look = Vector2.zero;
            runHeld = duckHeld = jumpHeld = jumpPressed = aimHeld = shootPressed = shootHeld = reloadPressed = usePressed = hidePressed = squadPressed = mapPressed = punchPressed = skipPressed = givePressed = false;
        }

        public void Step(float dt)
        {
            clock += dt;
            sinceHurt += dt;
            // Put away, or out again; wanting to shoot takes it out too.
            if (hidePressed) gunAway = !gunAway;
            else if (gunAway && (shootPressed || aimHeld)) gunAway = shootPressed = false;
            hidePressed = false;
            if (sinceHurt > HealsAfter && health > 0f) health = Mathf.Min(Most, health + HealsBy * dt);
            // (Aiming, the same hand turns the view less.)
            float turn = MouseTurn * game.cam.fieldOfView / Wide;
            yaw = Mathf.Repeat(yaw + look.x * turn, 360f);
            pitch = Mathf.Clamp(pitch - look.y * turn, -MostPitch, MostPitch);
            look = Vector2.zero;

            ducked = Mathf.MoveTowards(ducked, duckHeld ? 1f : 0f, dt * 6f);
            var flat = Quaternion.Euler(0f, yaw, 0f);
            var wish = Vector2.ClampMagnitude(move, 1f);
            Running = runHeld && wish.y > 0.1f && !duckHeld && !aimHeld;
            aimed = Mathf.MoveTowards(aimed, aimHeld && !game.shooting.Reloading && !game.punch.Busy ? 1f : 0f, dt * 6f);
            float top = TopSpeed * (Running ? RunBoost : 1f) * Mathf.Lerp(1f, DuckShare, ducked) * Mathf.Lerp(1f, AimShare, aimed) * (wish.y < 0f ? BackShare : 1f);
            velocity = Vector3.Lerp(velocity, flat * new Vector3(wish.x, 0f, wish.y) * top, 1f - Mathf.Exp(-(grounded ? Accel : Accel * 0.25f) * dt));

            if (grounded && jumpPressed) { vy = Mathf.Max(3.6f, stats.jump); grounded = false; jumps++; game.sounds?.Jump(); }
            else if (!grounded)
            {
                vy -= Gravity * dt;
                gliding = stats.CanGlide && jumpHeld && vy < 0f;
                if (gliding) vy = Mathf.Max(vy, -LandPlayer.GlideSink / stats.glide);
            }
            jumpPressed = false;

            var from = transform.position;
            var to = Go(from, velocity * dt);
            to.y = from.y + vy * dt;
            // What it bumps into takes its speed that way.
            if (dt > 0f) velocity = Vector3.ClampMagnitude(new Vector3((to.x - from.x) / dt, 0f, (to.z - from.z) / dt), Mathf.Max(velocity.magnitude, 0.01f));
            float g = game.finder.GroundY(to.x, to.z);
            if (grounded)
            {
                if (from.y - g > 0.6f) { grounded = false; vy = 0f; }
                else to.y = g;
            }
            if (!grounded && to.y <= g && vy <= 0f)
            {
                dip = Mathf.InverseLerp(1f, 11f, -vy) * 0.35f;
                game.look.Land(new Vector3(to.x, g, to.z), 1f, -vy);
                to.y = g;
                vy = 0f;
                grounded = true;
                gliding = false;
            }
            else if (!grounded) to.y = Mathf.Max(to.y, g);
            transform.position = to;

            float gone = new Vector2(to.x - from.x, to.z - from.z).magnitude;
            if (grounded && gone > 1e-4f)
            {
                walked += gone;
                bob += gone / StepEvery * Mathf.PI;
                if (walked >= StepEvery) { walked = 0f; steps++; game.sounds?.Step(); }
                // (The dust is behind it, not in its eyes.)
                game.look.Walk(this, to - flat * Vector3.forward * 0.6f, 1f, Running, firstPerson: true);
            }
            View(dt);
        }

        /// One step on the ground: round trunks, huts and villagers, not through walls, up cliffs or into deep water, but over
        /// bridges. Where it can't go straight on it slides along.
        Vector3 Go(Vector3 from, Vector3 by)
        {
            if (by.sqrMagnitude < 1e-10f) return from;
            if (May(from, from + by, out var p)) return p;
            var x = new Vector3(by.x, 0f, 0f);
            var z = new Vector3(0f, 0f, by.z);
            if (Mathf.Abs(by.x) < Mathf.Abs(by.z)) (x, z) = (z, x);
            if (May(from, from + x, out p)) return p;
            return May(from, from + z, out p) ? p : from;
        }

        bool May(Vector3 from, Vector3 to, out Vector3 p)
        {
            var way = game.finder;
            float run = new Vector2(to.x - from.x, to.z - from.z).magnitude;
            p = to;
            if (run < 1e-6f || game.camps?.town?.wall != null && game.camps.town.wall.Blocks(from, to)) return false;
            if (way.OnBridge(to.x, to.z, out _))
            {
                if (way.GroundY(to.x, to.z) - Mathf.Max(from.y, way.GroundY(from.x, from.z)) > 0.12f + run * Island.MaxClimb) return false;
            }
            else
            {
                p = game.island.Move(from, game.Aside(to, Radius), Radius, !grounded);
                if (new Vector2(p.x - from.x, p.z - from.z).sqrMagnitude < 1e-10f) return false;
                float deep = Island.Depth(p.x, p.z);
                if (deep > Island.WadeDepth && (deep > Island.Depth(from.x, from.z) || way.OnBridge(from.x, from.z, out _))) return false;
            }
            return !way.InWall(p.x, p.z) || way.InWall(from.x, from.z);
        }

        void View(float dt)
        {
            kick *= Mathf.Exp(-9f * dt);
            dip *= Mathf.Exp(-8f * dt);
            float sway = grounded ? Mathf.Clamp01(Speed / TopSpeed) * (1f - 0.8f * aimed) : 0f;
            var at = Eye + Vector3.up * (Mathf.Abs(Mathf.Sin(bob)) * 0.035f * sway - dip) + Look * Vector3.right * (Mathf.Cos(bob) * 0.012f * sway);
            at.y = Mathf.Max(at.y, game.finder.GroundY(at.x, at.z) + 0.35f);
            // Beaten, you sink down on your side.
            float down = game.fallen > 0f ? Mathf.SmoothStep(0f, 1f, game.fallen / 0.8f) : 0f;
            at.y = Mathf.Lerp(at.y, game.finder.GroundY(at.x, at.z) + 0.35f, down);
            game.cam.transform.SetPositionAndRotation(at, Look * Quaternion.Euler(-14f * down, 0f, 52f * down) * Quaternion.Euler(game.punch.Jolt));
            game.cam.transform.position += Look * Vector3.forward * (0.07f * Mathf.Max(0f, game.punch.Out));
            float wide = Mathf.Lerp(Wide + (Running ? 5f : 0f), Mathf.Min(55f, AimWide / game.shooting.n.zoom), aimed);
            // (A punch is quicker than that.)
            this.wide = dt > 0f && this.wide > 0f ? Mathf.Lerp(this.wide, wide, 1f - Mathf.Exp(-12f * dt)) : wide;
            game.cam.fieldOfView = this.wide + game.punch.Wide;
        }

        float wide;

        /// Where in its step it is, for the gun's sway.
        public float Bob => bob;
    }
}

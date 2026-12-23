using Spork.Cell;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// Something a shot can hit.
    public interface IHittable
    {
        /// Does a shot that goes from a to b cross it, and where?
        bool Crossed(Vector3 a, Vector3 b, out Vector3 at);
        /// True if it counted.
        bool Hit(float damage, Vector3 from, Vector3 at);
    }

    /// The gun's shots: how many are left, reloading, where each goes and what it does there.
    public class Shooting
    {
        // (The stand-in gun has the pistol's numbers from specs/war-stage.md. The gun maker will bring its own.)
        public const int Shots = 8;
        public const float Damage = 22f, Reach = 90f, Gap = 0.24f, ReloadTime = 1.5f;

        readonly WarStageGame game;
        public int left = Shots, fired, hits;
        /// Since the last shot; and how far reloading is (seconds, 0: it isn't).
        public float since = 9f, reload;
        public bool Reloading => reload > 0f;
        /// Where the last shot ended, and what it hit.
        public Vector3 lastAt;
        public IHittable lastHit;

        public Shooting(WarStageGame g) => game = g;

        /// How far a shot can stray, in degrees.
        public float Spread
        {
            get
            {
                var p = game.player;
                float s = 0.5f + 1.6f * Mathf.Clamp01(p.Speed / (p.TopSpeed * FirstPerson.RunBoost)) + (p.grounded ? 0f : 1.8f) + 0.8f * Mathf.Clamp01(1f - since / 0.4f);
                return s * Mathf.Lerp(1f, 0.25f, p.aimed) * Mathf.Lerp(1f, 0.7f, p.ducked);
            }
        }

        public void Step(float dt)
        {
            var p = game.player;
            since += dt;
            if (Reloading)
            {
                reload += dt;
                if (reload >= ReloadTime) { reload = 0f; left = Shots; }
            }
            // (Empty, it reloads by itself.)
            else if ((p.reloadPressed && left < Shots) || (left == 0 && since > 0.35f)) reload = Mathf.Max(dt, 1e-4f);
            else if (p.shootPressed && since >= Gap && left > 0) Fire();
            p.shootPressed = p.reloadPressed = false;
        }

        void Fire()
        {
            float spread = Spread;
            left--;
            fired++;
            since = 0f;
            var cam = game.cam.transform;
            var off = Random.insideUnitCircle * spread;
            Vector3 way = cam.rotation * Quaternion.Euler(off.y, off.x, 0f) * Vector3.forward;
            lastHit = Trace(game, cam.position, way, Reach, out lastAt);
            game.player.kick += 1.5f;
            game.hands.Flash(lastAt);
            var puffs = game.look.puffs;
            if (lastHit != null)
            {
                if (lastHit.Hit(Damage, cam.position, lastAt)) { hits++; game.hud.Struck(); }
            }
            else if ((lastAt - cam.position).magnitude < Reach - 0.5f)
            {
                // Dust, or spray, or splinters.
                float deep = Island.Depth(lastAt.x, lastAt.z);
                bool ground = lastAt.y < game.finder.GroundY(lastAt.x, lastAt.z) + 0.15f;
                puffs.Burst(lastAt, 0.06f, 7, 1.4f, 0.6f, 0.2f, ground && deep <= 0f ? LandLook.Dust(lastAt, 0.5f) : deep > 0f ? new Color(0.92f, 0.98f, 1f, 0.6f) : new Color(0.62f, 0.45f, 0.36f, 0.6f), 4f);
            }
            game.Bang(cam.position, lastAt);
        }

        /// Follows a shot until it meets something: a target, the ground, the sea, a trunk, a rock, a hut or a village wall.
        public static IHittable Trace(WarStageGame game, Vector3 from, Vector3 way, float reach, out Vector3 at)
        {
            const float step = 0.2f;
            var was = from;
            for (float t = step; t <= reach; t += step)
            {
                var p = from + way * t;
                foreach (var target in game.Targets) if (target.Crossed(was, p, out at)) return target;
                if (Solid(game, p))
                {
                    // (Look closer where it is between the last two steps.)
                    Vector3 a = was, b = p;
                    for (int i = 0; i < 6; i++) { var m = (a + b) * 0.5f; if (Solid(game, m)) b = m; else a = m; }
                    at = b;
                    return null;
                }
                was = p;
            }
            at = from + way * reach;
            return null;
        }

        /// Is this inside something that stops a shot?
        public static bool Solid(WarStageGame game, Vector3 p)
        {
            if (p.y < Mathf.Max(game.finder.GroundY(p.x, p.z), Island.WaterY(p.x, p.z))) return true;
            if (game.island.InObstacle(p, 0f, out var o) && !(o.tree && p.y > o.crown + 1.5f)) return true;
            return game.finder.walls.Count > 0 && p.y < Island.Height(p.x, p.z) + VillageWall.High && game.finder.InWall(p.x, p.z, 0f);
        }
    }
}

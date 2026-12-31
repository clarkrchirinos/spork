using System.Collections.Generic;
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
        /// A shot goes on for so many times the gun's reach, and never further than this.
        public const float Beyond = 2f, Farthest = 150f;

        readonly WarStageGame game;
        /// What the gun you carry can do.
        public GunNumbers n;
        GunType type;
        public int left, fired, hits;
        /// The damage of the last shot, all pellets together.
        public float lastDamage;
        /// Since the last shot; and how far reloading is (seconds, 0: it isn't).
        public float since = 9f, reload;
        public bool Reloading => reload > 0f;
        /// Where the last shot ended, and what it hit.
        public Vector3 lastAt;
        public IHittable lastHit;

        public Shooting(WarStageGame g) { game = g; SetGun(g.data.war.Gun); }

        /// Another gun, loaded.
        public void SetGun(GunDesign d)
        {
            type = d.type;
            n = d.Numbers();
            left = n.shots;
            reload = 0f;
            since = 9f;
        }

        /// How far a shot can stray, in degrees.
        public float Spread
        {
            get
            {
                var p = game.player;
                float s = 0.5f + 1.6f * Mathf.Clamp01(p.Speed / (p.TopSpeed * FirstPerson.RunBoost)) + (p.grounded ? 0f : 1.8f) + 0.8f * Mathf.Clamp01(1f - since / 0.4f);
                return s * n.spread * Mathf.Lerp(n.hip, 0.25f, p.aimed) * Mathf.Lerp(1f, 0.7f, p.ducked) + Cone;
            }
        }

        /// The pellets of one shot fly this far apart, aimed or not.
        float Cone => n.pellets > 1 ? 1.9f * n.spread : 0f;

        public void Step(float dt)
        {
            var p = game.player;
            since += dt;
            if (p.gunAway) { reload = 0f; p.shootPressed = p.reloadPressed = false; return; }
            // (One hand is busy punching.)
            if (game.punch.Busy) { p.shootPressed = p.reloadPressed = false; return; }
            if (p.shootPressed && left == 0) game.noises.Play(Noise.Empty);
            if (Reloading)
            {
                reload += dt;
                if (reload >= n.reload) { reload = 0f; left = n.shots; }
            }
            // (Empty, it reloads by itself.)
            else if ((p.reloadPressed && left < n.shots) || (left == 0 && since > 0.35f)) { reload = Mathf.Max(dt, 1e-4f); game.noises.Play(Noise.Reload); }
            else if ((p.shootPressed || n.goesOn && p.shootHeld) && since >= n.gap && left > 0) Fire();
            p.shootPressed = p.reloadPressed = false;
        }

        void Fire()
        {
            float spread = Spread;
            left--;
            fired++;
            game.noises.Play(WarSounds.Of(type));
            since = 0f;
            var cam = game.cam.transform;
            var puffs = game.look.puffs;
            float reach = Mathf.Min(n.reach * Beyond, Farthest), damage = 0f;
            IHittable struck = null;
            hitBy.Clear();
            Noise? met = null;
            var metAt = Vector3.zero;
            for (int i = 0; i < n.pellets; i++)
            {
                var off = Random.insideUnitCircle * spread;
                Vector3 way = cam.rotation * Quaternion.Euler(off.y, off.x, 0f) * Vector3.forward;
                // (All pellets are on their way before the first one tips a target over.)
                var hit = Trace(game, cam.position, way, reach, out lastAt);
                if (hit != null) 
                {
                    float by = n.DamageAt((lastAt - cam.position).magnitude);
                    struck = hit;
                    damage += by;
                    int k = hitBy.FindIndex(h => h.who == hit);
                    if (k < 0) hitBy.Add((hit, by, lastAt)); else hitBy[k] = (hit, hitBy[k].damage + by, lastAt);
                }
                else if ((lastAt - cam.position).magnitude < reach - 0.5f)
                {
                    // Dust, or spray, or splinters.
                    float deep = Island.Depth(lastAt.x, lastAt.z);
                    bool ground = lastAt.y < game.finder.GroundY(lastAt.x, lastAt.z) + 0.15f;
                    // (One sound, however many pellets.)
                    if (deep <= 0f || !ground) (met, metAt) = (ground ? Noise.Hitdirt : Noise.Hitwood, lastAt);
                    game.sparks.Chips(lastAt, -way, n.pellets > 1 ? 3 : 9, deep > 0f ? new Color(0.85f, 0.95f, 1f) : ground ? LandLook.Dust(lastAt, 1f) : new Color(0.5f, 0.36f, 0.26f), 3f, !ground);
                    // (And a column of it goes straight up.)
                    if (ground && n.pellets == 1) for (int j = 0; j < 4; j++) puffs.Add(lastAt, Vector3.up * puffs.R(0.8f, 2.6f), puffs.R(0.4f, 0.8f), 0.07f, puffs.R(0.18f, 0.34f), deep > 0f ? new Color(0.92f, 0.98f, 1f, 0.55f) : LandLook.Dust(lastAt, 0.45f), 3f);
                    puffs.Burst(lastAt, 0.06f, n.pellets > 1 ? 3 : 7, 1.4f, 0.6f, 0.2f, ground && deep <= 0f ? LandLook.Dust(lastAt, 0.5f) : deep > 0f ? new Color(0.92f, 0.98f, 1f, 0.6f) : new Color(0.62f, 0.45f, 0.36f, 0.6f), 4f);
                }
                if (hit != null) hitAt = lastAt;
                if (i < 4) game.hands.Flash(lastAt, i == 0);
            }
            if (met.HasValue) game.noises.Play(met.Value, metAt);
            lastHit = struck;
            lastDamage = damage;
            game.player.kick += n.kick;
            // (Pellets can hit several; each gets its own.)
            bool counts = false;
            foreach (var (who, by, at) in hitBy) counts |= who.Hit(by, game.player.transform.position, at);
            if (struck != null) lastAt = hitAt;
            if (counts) { hits++; game.hud.Struck(damage); }
            game.Bang(cam.position, lastAt, n.loud);
        }

        Vector3 hitAt;
        readonly List<(IHittable who, float damage, Vector3 at)> hitBy = new List<(IHittable, float, Vector3)>();

        /// Follows a shot until it meets something: a target, the ground, the sea, a trunk, a rock, a hut or a village wall.
        public static IHittable Trace(WarStageGame game, Vector3 from, Vector3 way, float reach, out Vector3 at)
        {
            const float step = 0.2f;
            var was = from;
            var others = game.camps == null ? new List<Soldier>() : new List<Soldier>(game.camps.Hittable);
            for (float t = step; t <= reach; t += step)
            {
                var p = from + way * t;
                foreach (var target in game.Targets) if (target.Crossed(was, p, out at)) return target;
                foreach (var s in others) if (s.Crossed(was, p, out at)) return s;
                var gate = game.camps?.town?.wall;
                if (gate != null && gate.Crossed(was, p, out at)) return gate;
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
            return game.finder.walls.Count > 0 && p.y < Island.Height(p.x, p.z) + game.finder.wallHigh && (game.finder.InWall(p.x, p.z, 0f) || game.camps?.town?.wall != null && game.camps.town.wall.Solid(p));
        }
    }
}

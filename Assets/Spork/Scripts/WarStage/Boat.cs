using System.Collections.Generic;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// Your raft on the beach, and the way over the sea: you stand on it with your squad while the beach grows small, and on the
    /// other side it comes in from the sea.
    public class Boat
    {
        public enum Trip { None, Leaving, Arriving }
        public const float LeaveFor = 5.5f, ArriveFor = 4.8f, Far = 34f, Near = 4.5f;

        readonly WarStageGame game;
        public readonly Transform raft;
        /// Where you step on it (dry), where it lies, and the way out to sea.
        public readonly Vector3 beach;
        public readonly Vector3 dock, away;
        public Trip trip;
        public float t;
        int to;
        float clock;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// Beaches where it can lie: open, by the sea, and to be walked to.
        public static List<Vector3> Beaches(WarStageGame g)
        {
            var spots = new List<Vector3>();
            for (int a = 0; a < 360; a += 3)
            {
                float x = Mathf.Cos(a * Mathf.Deg2Rad), z = Mathf.Sin(a * Mathf.Deg2Rad), coast = Island.CoastAt(x, z);
                for (float k = 0.975f; k > 0.88f; k -= 0.01f)
                {
                    var p = g.Ground(new Vector3(x, 0f, z) * coast * k);
                    if (p.y < 0.3f || p.y > WayFinder.BeachTop || Island.Normal(p.x, p.z).y < 0.85f || g.island.InObstacle(p, 2.5f, out _) || !g.finder.Snap(p, 1f, out var spot)) continue;
                    spots.Add(spot);
                    break;
                }
            }
            return spots;
        }

        /// The beach nearest to a place (your village), but not right in it.
        public static Vector3 NearBeach(WarStageGame g, Vector3 from)
        {
            var spots = Beaches(g);
            spots.Sort((a, b) => Flat(a - from).sqrMagnitude.CompareTo(Flat(b - from).sqrMagnitude));
            var way = new List<Vector3>();
            foreach (var p in spots) if (Flat(p - from).magnitude > 14f && g.finder.Find(from, p, way) && g.finder.Find(p, from, way)) return p;
            return g.finder.Landings(1)[0];
        }

        /// Where you land on another island: the beach with the most open ground behind it.
        public static Vector3 Landing(WarStageGame g)
        {
            var best = Vector3.zero;
            float least = float.MaxValue;
            var way = new List<Vector3>();
            var middle = g.Ground(new Vector3(Island.NestSpot.x, 0f, Island.NestSpot.y));
            foreach (var p in Beaches(g))
            {
                var inland = -Flat(p).normalized;
                float bad = 0f;
                for (int i = -2; i <= 2; i++)
                    for (float d = 4f; d < 17f; d += 4f)
                    {
                        var q = g.Ground(p + Quaternion.Euler(0f, i * 22f, 0f) * inland * d);
                        bad += (g.Free(q, 1.2f) ? 0f : 1.5f) + (g.finder.Stands(q) ? 0f : 1f) + Mathf.Max(0f, Mathf.Abs(q.y - p.y) - d * 0.3f);
                    }
                if (bad >= least || !g.finder.Find(p, middle, way) || !g.finder.Find(middle, p, way)) continue;
                (least, best) = (bad, p);
            }
            return best == Vector3.zero ? g.finder.Landings(1)[0] : best;
        }

        /// Where a raft lies before a beach.
        public static Vector3 Dock(Vector3 beach)
        {
            Vector3 way = Flat(beach).normalized, p = beach;
            for (int i = 0; i < 120 && Island.Depth(p.x, p.z) < 0.35f; i++) p += way * 0.4f;
            p += way * 3f;
            p.y = Island.SeaY;
            return p;
        }

        public Boat(WarStageGame g, Vector3 at)
        {
            game = g;
            beach = at;
            away = Flat(at).normalized;
            dock = Dock(at);
            raft = StrangerHuts.Raft(g.transform, g.Colour);
            g.island.obstacles.Add(new Island.Obstacle { at = new Vector2(dock.x, dock.z), radius = 2.4f, top = 0.8f, foot = -2f });
            Float(0f, 0f);
        }

        /// So far out, and turned so far round to the sea (0 to 1).
        void Float(float far, float turned) => Float(raft, dock, away, far, turned, clock);
        public static void Float(Transform raft, Vector3 dock, Vector3 away, float far, float turned, float clock)
        {
            float sway = Mathf.Lerp(0.25f, 1f, far / 12f);
            raft.SetPositionAndRotation(dock + away * far + Vector3.up * (0.1f + 0.09f * sway * Mathf.Sin(clock * 1.7f)),
                Quaternion.LookRotation(-away) * Quaternion.Euler(0f, 180f * turned, 0f) * Quaternion.Euler(2.2f * sway * Mathf.Sin(clock * 1.3f), 0f, 3f * sway * Mathf.Sin(clock * 1.1f + 1f)));
        }

        public bool Beside => trip == Trip.None && game.fallen <= 0f && !(game.camps?.landing?.On ?? false) && Flat(game.player.transform.position - beach).magnitude < Near;

        public void Leave(int island)
        {
            if (trip != Trip.None) return;
            (trip, t, to) = (Trip.Leaving, 0f, island);
            game.camps.squad.Aboard(true);
        }

        public void Arrive()
        {
            (trip, t) = (Trip.Arriving, 0f);
            game.camps.squad.Aboard(true);
        }

        /// How dark the screen is on the way.
        public float Dark => trip == Trip.Leaving ? Mathf.Clamp01((t - LeaveFor + 1.1f) / 0.9f) : trip == Trip.Arriving ? Mathf.Clamp01(1f - t / 0.9f) : 0f;

        public void Step(float dt)
        {
            clock += dt;
            if (trip == Trip.None) { if (Flat(game.player.transform.position - dock).magnitude < 120f) Float(0f, 0f); return; }
            t += dt;
            bool leaving = trip == Trip.Leaving;
            float k = Mathf.Clamp01(t / (leaving ? LeaveFor : ArriveFor));
            if (leaving) Float(Far * k * k, Mathf.SmoothStep(0f, 1f, t / 2.4f)); else Float(Far * (1f - k) * (1f - k), 0f);
            game.camps.squad.OnBoard(raft, dt);

            // Leaving you look back at the beach, past your squad and the mast; arriving you look ahead.
            var cam = game.cam.transform;
            float high = StrangerHuts.Deck + Mathf.Min(1.75f, game.player.tall);
            var at = raft.TransformPoint(leaving ? new Vector3(0.55f, high, 2.9f) : new Vector3(0f, high + 0.35f, -0.1f));
            var see = leaving ? game.Ground(beach - away * 14f) + Vector3.up * 2.5f : beach - away * 5f + Vector3.up * 0.4f;
            var flat = Quaternion.LookRotation(see - at);
            // (While it turns round, the view stays level.)
            cam.SetPositionAndRotation(at, Quaternion.Slerp(flat, raft.rotation * (leaving ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity), 0.12f));
            game.cam.fieldOfView = FirstPerson.Wide;
            if (t < (leaving ? LeaveFor : ArriveFor)) return;
            trip = Trip.None;
            if (leaving) { game.Travel(to); return; }
            game.camps.squad.Aboard(false);
            game.Landed();
        }
    }
}

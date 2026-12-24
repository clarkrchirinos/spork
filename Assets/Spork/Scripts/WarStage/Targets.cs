using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// Something to shoot at: a straw disc (one slides from side to side) or a jar on a post. It comes back after a while.
    public class RangeTarget : IHittable
    {
        public enum Kind { Disc, Slider, Jar }
        public const float DiscSize = 0.55f, JarSize = 0.24f, DownFor = 2.6f, JarGone = 5f, SlideFar = 2.2f;

        public Kind kind;
        public Transform root, thing;
        /// Where it stands, and which way it faces (to where you start).
        public Vector3 at, facing;
        public int hits;
        /// Since it was hit (it is up when this is long ago).
        public float since = 99f;
        public bool Up => since > (kind == Kind.Jar ? JarGone : DownFor);
        float clock, tip;

        public Vector3 Middle => thing.TransformPoint(kind == Kind.Jar ? new Vector3(0f, 0.2f, 0f) : new Vector3(0f, 1.25f, 0f));

        public bool Crossed(Vector3 a, Vector3 b, out Vector3 where)
        {
            where = b;
            if (!Up) return false;
            var m = Middle;
            if (kind == Kind.Jar)
            {
                var near = a + Vector3.ClampMagnitude(Vector3.Project(m - a, b - a), (b - a).magnitude);
                if (Vector3.Dot(m - a, b - a) < 0f || (near - m).magnitude > JarSize) return false;
                where = near;
                return true;
            }
            var n = thing.forward;
            float da = Vector3.Dot(a - m, n), db = Vector3.Dot(b - m, n);
            if (da * db > 0f || Mathf.Approximately(da, db)) return false;
            where = Vector3.Lerp(a, b, da / (da - db));
            return (where - m).magnitude <= DiscSize;
        }

        public bool Hit(float damage, Vector3 from, Vector3 where)
        {
            if (!Up) return false;
            hits++;
            since = 0f;
            var puffs = look.puffs;
            noises.Play(kind == Kind.Jar ? Noise.Jar : Noise.Hitwood, Middle);
            if (kind == Kind.Jar)
                for (int i = 0; i < 22; i++) puffs.Add(Middle, new Vector3(puffs.R(-1f, 1f), puffs.R(0.2f, 1.6f), puffs.R(-1f, 1f)) * 2.6f, puffs.R(0.6f, 1.1f), puffs.R(0.05f, 0.11f), 0.04f, i % 3 == 0 ? new Color(0.85f, 0.66f, 0.5f) : clay, 9f);
            else
                for (int i = 0; i < 10; i++) puffs.Add(where, facing * puffs.R(0.5f, 2.4f) + new Vector3(puffs.R(-1f, 1f), puffs.R(0f, 1.6f), puffs.R(-1f, 1f)), puffs.R(0.5f, 0.9f), 0.05f, 0.03f, StrangerHuts.Thatch, 6f);
            return true;
        }

        public void Step(float dt)
        {
            clock += dt;
            since += dt;
            if (kind == Kind.Jar)
            {
                bool on = Up;
                if (thing.gameObject.activeSelf != on) thing.gameObject.SetActive(on);
                // It pops up again, a little too big at first.
                float k = since - JarGone;
                thing.localScale = Vector3.one * (k > 0f && k < 1f ? 1f - Mathf.Exp(-k * 7f) * Mathf.Cos(k * 15f) : 1f);
                return;
            }
            // Over backwards with a little bounce, and slowly up again.
            float want = since < DownFor - 0.4f ? 1f : 0f;
            tip = Mathf.MoveTowards(tip, want, dt * (want > 0f ? 6f : 2.6f));
            float bounce = since < 1f ? 7f * Mathf.Exp(-since * 5f) * Mathf.Abs(Mathf.Sin(since * 14f)) : 0f;
            thing.localRotation = Quaternion.Euler(-(82f * tip * tip - bounce * tip), 0f, 0f);
            if (kind == Kind.Slider) thing.localPosition = new Vector3(SlideFar * Mathf.Sin(clock * 0.8f), 0f, 0f);
        }

        LandLook look;
        WarSounds noises;
        static readonly Color clay = new Color(0.78f, 0.42f, 0.27f);

        static void Part(Transform parent, string name, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(parent, name, MeshKit.Cached("range " + name + " " + parent.name, build), CellAssets.part, c);

        static RangeTarget Make(WarStageGame game, Kind kind, Vector3 at, Vector3 from)
        {
            var t = new RangeTarget { kind = kind, at = at, facing = Vector3.ProjectOnPlane(from - at, Vector3.up).normalized, look = game.look, noises = game.noises };
            t.root = new GameObject("target").transform;
            t.root.SetParent(game.transform, false);
            t.root.SetPositionAndRotation(at, Quaternion.LookRotation(t.facing));
            t.thing = new GameObject(kind == Kind.Jar ? "jar" : "disc").transform;
            t.thing.SetParent(t.root, false);
            Color wood = StrangerHuts.Log, cream = new Color(1f, 0.94f, 0.82f);
            if (kind == Kind.Jar)
            {
                Part(t.root, "post", wood, b => StrangerHuts.Stick(b, Vector3.down * 0.4f, Vector3.up * 0.98f, 0.1f, 0.08f));
                Part(t.root, "slabs", new Color(0.6f, 0.58f, 0.64f), b => MeshKit.Cone(b, StrangerHuts.Up(0f, 0.95f, 0f), 14, 0.2f, 0.07f, 0.22f));
                t.thing.localPosition = Vector3.up * 1.02f;
                Part(t.thing, "jars", clay, b =>
                {
                    MeshKit.Sphere(b, MeshKit.TRS(Vector3.up * 0.17f, Vector3.zero, new Vector3(0.19f, 0.18f, 0.19f)), 16, 10);
                    MeshKit.Cone(b, StrangerHuts.Up(0f, 0.31f, 0f), 14, 0.09f, 0.1f, 0.13f);
                });
                Part(t.thing, "band", game.Colour, b => StrangerHuts.Bent(b, 20, 0.022f, k => StrangerHuts.Round(k * StrangerHuts.Whole, 0.185f, 0.18f)));
                return t;
            }
            if (kind == Kind.Slider)
                Part(t.root, "rods", wood, b =>
                {
                    // It runs along a pole between two posts.
                    foreach (float s in new[] { -1f, 1f }) StrangerHuts.Stick(b, new Vector3(s * 2.95f, -0.4f, -0.12f), new Vector3(s * 2.95f, 0.75f, -0.12f), 0.09f, 0.075f);
                    StrangerHuts.Stick(b, new Vector3(-3.05f, 0.5f, -0.12f), new Vector3(3.05f, 0.5f, -0.12f), 0.045f, 0.045f);
                });
            Part(t.thing, "poles", wood, b =>
            {
                foreach (float s in new[] { -1f, 1f }) StrangerHuts.Stick(b, new Vector3(s * 0.42f, kind == Kind.Slider ? 0.3f : -0.15f, -0.07f), new Vector3(s * 0.12f, 1.7f, -0.09f), 0.045f, 0.035f);
            });
            // Straw wound into a disc, with painted rings.
            var across = Matrix4x4.Translate(new Vector3(0f, 1.25f, 0f));
            void Ring(string name, Color c, float r, float thick) => Part(t.thing, name, c, b => MeshKit.Cone(b, across * MeshKit.TRS(Vector3.back * 0.05f, Vector3.zero, Vector3.one), 36, r, thick, r));
            Ring("weave", StrangerHuts.Tan, DiscSize, 0.09f);
            Part(t.thing, "rim", StrangerHuts.Thatch, b => StrangerHuts.Bent(b, 40, 0.05f, k => new Vector3(0f, 1.25f, 0f) + new Vector3(Mathf.Cos(k * StrangerHuts.Whole), Mathf.Sin(k * StrangerHuts.Whole), 0f) * DiscSize));
            Ring("outer paint", game.Colour, 0.43f, 0.1f);
            Ring("inner paint", cream, 0.29f, 0.11f);
            Ring("middle paint", new Color(1f, 0.72f, 0.2f), 0.14f, 0.12f);
            return t;
        }

        /// Discs from near to far, jars to the side, and one that slides: each where it can be seen from the start.
        public static List<RangeTarget> Place(WarStageGame game, Vector3 start, out float facing)
        {
            var eye = start + Vector3.up * game.player.tall;
            Vector3 On(float turn, float far) => game.Ground(start + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * far);
            bool Fits(Kind kind, Vector3 p, float room, List<RangeTarget> others)
            {
                if (Island.Depth(p.x, p.z) > -0.1f || !game.Free(p, room) || Island.Normal(p.x, p.z).y < 0.86f || (p - game.fireAt).magnitude < 2.6f || game.finder.InWall(p.x, p.z)) return false;
                if (game.Folk.Exists(f => (f.at - p).magnitude < 1.6f)) return false;
                if (others.Exists(o => (o.at - p).magnitude < (o.kind == Kind.Slider ? 4.2f : 1.5f) + room)) return false;
                // Not before or behind another one, as seen from the start.
                float Half(Kind k) => k == Kind.Slider ? 2.95f : k == Kind.Disc ? 0.7f : 0.3f;
                foreach (var o in others)
                {
                    Vector3 a = Vector3.ProjectOnPlane(p - start, Vector3.up), b = Vector3.ProjectOnPlane(o.at - start, Vector3.up);
                    if (Vector3.Angle(a, b) < (Mathf.Atan(Half(kind) / a.magnitude) + Mathf.Atan(Half(o.kind) / b.magnitude)) * Mathf.Rad2Deg) return false;
                }
                Vector3 to = p + Vector3.up * 1.25f;
                float far = (to - eye).magnitude;
                for (float t = 0.6f; t < far - 0.3f; t += 0.3f)
                {
                    var q = Vector3.Lerp(eye, to, t / far);
                    if (Shooting.Solid(game, q + Vector3.down * 0.45f) || game.island.InObstacle(q, 0.35f, out _)) return false;
                    if (game.Folk.Exists(f => Vector3.ProjectOnPlane(f.at - q, Vector3.up).magnitude < 1f)) return false;
                }
                return true;
            }
            var wants = new[] { (Kind.Disc, 8f), (Kind.Slider, 15f), (Kind.Disc, 13f), (Kind.Disc, 20f), (Kind.Disc, 28f), (Kind.Disc, 38f), (Kind.Jar, 7f), (Kind.Jar, 8.5f), (Kind.Jar, 10f) };
            List<RangeTarget> best = null;
            var spots = new List<(Kind kind, Vector3 at)>();
            facing = 0f;
            // The side with room for the most of them. (First only the places; then the models.)
            for (float way = 0f; way < 360f; way += 15f)
            {
                var found = new List<RangeTarget>();
                foreach (var (kind, far) in wants)
                    for (int i = 0; i < 63; i++)
                    {
                        // From the middle outwards; if need be a bit nearer.
                        float turn = way + (i % 21 + 1) / 2 * (i % 2 == 0 ? -1f : 1f) * 5f, d = far * (1f - 0.16f * (i / 21));
                        var p = On(turn, d);
                        if (!Fits(kind, p, kind == Kind.Slider ? 2.9f : 0.6f, found)) continue;
                        found.Add(new RangeTarget { kind = kind, at = p });
                        break;
                    }
                if (best != null && found.Count <= best.Count) continue;
                best = found;
                facing = way;
                if (found.Count == wants.Length) break;
            }
            foreach (var t in best) spots.Add((t.kind, t.at));
            var list = new List<RangeTarget>();
            foreach (var (kind, at) in spots) list.Add(Make(game, kind, at, start));
            return list;
        }
    }
}

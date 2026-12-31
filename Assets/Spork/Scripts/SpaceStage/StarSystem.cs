using System.Collections.Generic;
using Spork.Cell;
using Spork.Menu;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// One star and all that goes round it. Places are measured from the sun; the ship stays in the middle of the world and all of this is
    /// moved instead, for far from the middle the numbers aren't exact enough.
    public class StarSystem : MonoBehaviour
    {
        /// The ball's share of the sun's card (see SpaceSun.shader).
        const float SunFill = 0.24f;

        /// What one can't fly into: where it is, and how big.
        public readonly struct Body
        {
            public readonly Vector3 at;
            public readonly float radius, gap;
            /// (Null: the sun.)
            public readonly PlanetPlan plan;
            public Body(Vector3 at, float radius, float gap, PlanetPlan plan) => (this.at, this.radius, this.gap, this.plan) = (at, radius, gap, plan);
        }

        public Star star;
        public readonly List<Body> bodies = new List<Body>();
        public readonly List<Globe> globes = new List<Globe>();
        public Light sunlight;
        Transform sun;
        Material fire;
        void OnDestroy() { if (fire != null) CellAssets.Kill(fire); }

        public static StarSystem Make(Star star, Light sunlight)
        {
            var s = new GameObject("Star " + star.name).AddComponent<StarSystem>();
            s.star = star;
            s.sunlight = sunlight;
            s.fire = new Material(Sea.Look("SpaceSun")) { name = "sun", hideFlags = HideFlags.DontSave };
            s.fire.SetColor("_Hot", star.hot);
            s.fire.SetColor("_Warm", star.warm);
            s.fire.SetColor("_Edge", star.edge);
            s.sun = MenuArt.Card("sun", s.transform, s.fire, null, Color.white, 0);
            s.sun.localScale = Vector3.one * star.radius * 2f / SunFill;
            s.bodies.Add(new Body(Vector3.zero, star.radius, star.radius * 0.35f, null));
            foreach (var p in star.planets)
            {
                s.globes.Add(Globe.Make(s.transform, p, star.light));
                s.bodies.Add(new Body(p.at, p.radius, Mathf.Max(28f, p.radius * 0.045f), p));
            }
            return s;
        }

        public Globe Of(PlanetPlan p) => globes[p.index];

        /// The body whose ground is nearest, and how far that is.
        public (Body body, float far) Nearest(Vector3 at)
        {
            var best = bodies[0];
            float least = float.MaxValue;
            foreach (var b in bodies) { float d = (at - b.at).magnitude - b.radius; if (d < least) (least, best) = (d, b); }
            return (best, least);
        }

        /// How much of the sun reaches a place: 0 in a planet's shadow.
        public float Sunny(Vector3 at)
        {
            float light = 1f;
            var way = -at.normalized;
            foreach (var b in bodies)
            {
                if (b.plan == null) continue;
                var to = b.at - at;
                float along = Vector3.Dot(to, way);
                if (along <= 0f || along > at.magnitude) continue;
                light = Mathf.Min(light, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(b.radius * 0.97f, b.radius * 1.04f, (to - way * along).magnitude)));
            }
            return light;
        }

        /// The ship is here now.
        public void Step(float dt, Vector3 ship, Camera cam)
        {
            transform.position = -ship;
            foreach (var g in globes) g.Step(dt);
            var eye = cam.transform.position;
            sun.rotation = Quaternion.LookRotation(sun.position - eye, cam.transform.up);
            float light = Sunny(ship);
            sunlight.transform.rotation = Quaternion.LookRotation(ship.normalized);
            sunlight.color = star.light;
            sunlight.intensity = 2.1f * light;
            // A planet close by throws its light back on the ship.
            var (near, far) = Nearest(ship);
            if (near.plan == null) { Firelight.Dark(); return; }
            var away = (ship - near.at).normalized;
            float close = Mathf.Clamp01(1f - far / (near.radius * 0.7f)), day = Mathf.Clamp01(Vector3.Dot(away, -ship.normalized) * 0.8f + 0.25f);
            Firelight.Shine(-away * 40f, 90f, Color.Lerp(near.plan.mid, near.plan.sky, near.plan.air * 0.5f).linear * (close * day * 1.6f));
        }
    }
}

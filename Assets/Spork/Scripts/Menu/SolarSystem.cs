using System.Collections.Generic;
using UnityEngine;

namespace Spork.Menu
{
    /// The menu's solar system: a glowing sun with five planets going round it on tilted paths, among twinkling
    /// stars. The third planet out is home: the planet drawing, with its pink sky, lit from the sun.
    public class SolarSystem : MonoBehaviour
    {
        /// How far the paths are tipped toward the camera from edge-on (degrees): small, so they look like flat ovals.
        public const float Tilt = 20f;
        /// Which planet is home (counting out from the sun, from 0).
        public const int HomeIndex = 2;

        public class Body
        {
            public string name;
            public float orbit, radius, speed, angle;
            public Transform holder, ball, shade, ringBack, ringFront, path;
            public PlanetView home;
            /// Its main colour (its pieces are this colour when it blows up).
            public Color color;
            /// When it blew up (on the system's clock), or below 0 if it is whole.
            public float blownAt = -1f;
            /// Where it is in the world now.
            public Vector3 Position => holder.position;
        }

        public readonly List<Body> bodies = new List<Body>();
        public readonly List<Transform> stars = new List<Transform>();
        readonly List<(float size, float phase, float speed)> twinkle = new List<(float size, float phase, float speed)>();
        public Transform sun, corona;
        public float clock;

        /// The planets: name, distance from the sun, size, colour, picture, and where on its path it starts (degrees;
        /// 270 is nearest the camera).
        static readonly (string name, float orbit, float radius, Color color, int look, float start)[] Planets =
        {
            ("Cinder", 1.45f, 0.15f, new Color(0.74f, 0.64f, 0.58f), 0, 30f),
            ("Amber", 2.3f, 0.25f, new Color(0.98f, 0.74f, 0.4f), 0, 160f),
            ("Home", 3.3f, 0.36f, Color.white, 2, 250f),
            ("Coral", 4.3f, 0.2f, new Color(0.9f, 0.48f, 0.44f), 0, 330f),
            ("Giant", 5.4f, 0.55f, new Color(0.6f, 0.76f, 0.98f), 1, 120f),
        };

        public Body Home => bodies[HomeIndex];

        /// Builds it all round this object's position. camPos is the camera's position (the stars go behind, round it).
        public void Build(Material planetMaterial, Material flat, Vector3 camPos, int starCount = 900)
        {
            flatMat = flat;
            PlanetView.AddStars(transform, flat, starCount, camPos - transform.position, 70f, 11, stars, twinkle);

            corona = MenuArt.Card("Sun glow", transform, flat, MenuArt.Dot, new Color(1f, 0.55f, 0.22f, 0.75f), -5);
            corona.localScale = Vector3.one * 4.2f;
            sun = MenuArt.Card("Sun", transform, flat, MenuArt.SkyGlow, new Color(2.6f, 1.8f, 0.85f, 1f), 0);
            sun.localScale = Vector3.one * 1.55f;

            var plane = Quaternion.Euler(90f - Tilt, 0f, 0f);
            foreach (var p in Planets)
            {
                var b = new Body { name = p.name, orbit = p.orbit, radius = p.radius, angle = p.start, speed = 30f / Mathf.Pow(p.orbit, 1.5f),
                    color = p.look == 2 ? new Color(0.36f, 0.58f, 0.95f) : p.color };
                // The path: a thin circle lying in the tipped plane, so it shows as an oval.
                b.path = MenuArt.Card(p.name + " path", transform, flat, MenuArt.Orbit, new Color(0.7f, 0.76f, 1f, 0.16f), -800);
                b.path.localRotation = plane;
                b.path.localScale = Vector3.one * p.orbit * 2f / 0.985f;

                b.holder = new GameObject(p.name).transform;
                b.holder.SetParent(transform, false);
                if (p.look == 2)
                {
                    b.home = b.holder.gameObject.AddComponent<PlanetView>();
                    b.home.manual = true;
                    b.home.Build(planetMaterial, flat, p.radius, 0, Vector3.zero, 1f);
                }
                else
                {
                    b.ball = MenuArt.Card("Ball", b.holder, flat, p.look == 1 ? MenuArt.Bands : MenuArt.Ball, p.color, 0);
                    b.ball.localScale = Vector3.one * p.radius * 2f / 0.98f;
                    b.shade = MenuArt.Card("Night side", b.holder, flat, MenuArt.Shade, Color.white, 0);
                    b.shade.localScale = b.ball.localScale * 1.01f;
                    if (p.look == 1)
                    {
                        var ringCol = new Color(0.92f, 0.86f, 0.74f, 0.75f);
                        b.ringBack = MenuArt.Card("Ring (back)", b.holder, flat, MenuArt.RingBack, ringCol, 0);
                        b.ringFront = MenuArt.Card("Ring (front)", b.holder, flat, MenuArt.RingFront, ringCol, 0);
                        foreach (var r in new[] { b.ringBack, b.ringFront })
                        {
                            r.localScale = new Vector3(p.radius * 4.2f, p.radius * 4.2f * 0.3f, 1f);
                            r.localRotation = Quaternion.Euler(0f, 0f, -14f);
                        }
                    }
                }
                bodies.Add(b);
            }
            Step(0f);
        }

        /// One frame, dt seconds long: the planets move along their paths (inner ones faster), turn to the sun's
        /// light, and pass in front of or behind the sun and each other; the stars twinkle.
        public void Step(float dt)
        {
            clock += dt;
            PlanetView.Twinkle(stars, twinkle, clock);
            StepBlasts();
            float s = Mathf.Sin(Tilt * Mathf.Deg2Rad), c = Mathf.Cos(Tilt * Mathf.Deg2Rad);
            foreach (var b in bodies)
            {
                b.angle = (b.angle + b.speed * dt) % 360f;
                float a = b.angle * Mathf.Deg2Rad;
                // Along the path in the tipped plane: across, then up-and-away.
                var local = new Vector3(Mathf.Cos(a) * b.orbit, Mathf.Sin(a) * b.orbit * s, Mathf.Sin(a) * b.orbit * c);
                b.holder.localPosition = local;
                // Nearer things draw over farther ones (the sun is at 0).
                int order = Mathf.Clamp(Mathf.RoundToInt(-local.z * 60f), -700, 700);
                // The sun's light: from the sun toward the planet, as seen on screen.
                var toSun = new Vector2(-local.x, -local.y);
                if (b.home != null)
                {
                    b.home.Step(dt);
                    b.home.LightFrom(toSun);
                    b.home.SetOrder(order);
                }
                else
                {
                    SetOrder(b.ball, order);
                    SetOrder(b.shade, order + 1);
                    SetOrder(b.ringBack, order - 2);
                    SetOrder(b.ringFront, order + 2);
                    // The shade's light side is its right: turn it to face the sun.
                    b.shade.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(toSun.y, toSun.x) * Mathf.Rad2Deg);
                }
            }
        }

        static void SetOrder(Transform t, int order)
        {
            if (t != null) t.GetComponent<Renderer>().sortingOrder = order;
        }


        // ---------------- The hidden joke: click a planet and it blows up (then slowly forms again) ----------------

        /// How long a blown-up planet stays gone, and how long it then takes to grow back (seconds).
        public const float GoneFor = 4f, RegrowFor = 1.2f;
        public const int Bits = 18;

        public class Blast
        {
            public Body body;
            public Vector3 at;
            public float age;
            public Transform flash, ring;
            public readonly List<(Transform t, Vector3 v, float spin, float size)> bits = new List<(Transform, Vector3, float, float)>();
        }

        public readonly List<Blast> blasts = new List<Blast>();
        Material flatMat;
        readonly System.Random blastRng = new System.Random(23);

        /// Whether a planet is blown up just now (gone, or still growing back).
        public bool IsBlownUp(Body b) => b.blownAt >= 0f;

        /// The planet under a point on the screen (the nearest one, if they overlap), or null.
        public Body BodyAt(Vector2 screen, Camera cam)
        {
            if (cam == null) return null;
            Body best = null;
            float bestDepth = float.MaxValue;
            foreach (var b in bodies)
            {
                if (IsBlownUp(b)) continue;
                var c = cam.WorldToScreenPoint(b.Position);
                if (c.z <= 0f) continue;
                var edge = cam.WorldToScreenPoint(b.Position + cam.transform.right * b.radius);
                // A little extra round small planets, so they are easy to hit.
                float r = Mathf.Max(14f, (edge - c).magnitude * 1.15f);
                if (((Vector2)c - screen).sqrMagnitude <= r * r && c.z < bestDepth) { best = b; bestDepth = c.z; }
            }
            return best;
        }

        /// Blows a planet up: a flash, a ring of fire, and its pieces flying out; the planet is gone for a while.
        public void Explode(Body b)
        {
            if (b == null || IsBlownUp(b)) return;
            b.blownAt = clock;
            b.holder.gameObject.SetActive(false);
            var bl = new Blast { body = b, at = b.holder.localPosition };
            int front = 760;
            bl.flash = MenuArt.Card("Blast flash", transform, flatMat, MenuArt.Dot, Color.clear, front + 2);
            bl.ring = MenuArt.Card("Blast ring", transform, flatMat, MenuArt.Ring, Color.clear, front + 1);
            float R() => (float)blastRng.NextDouble();
            for (int i = 0; i < Bits; i++)
            {
                float a = (i + R() * 0.8f) / Bits * Mathf.PI * 2f, speed = b.radius * (6f + 9f * R());
                var v = new Vector3(Mathf.Cos(a), Mathf.Sin(a), (R() - 0.5f) * 0.6f) * speed;
                var t = MenuArt.Card("Blast bit", transform, flatMat, i % 3 == 0 ? MenuArt.Dot : MenuArt.Ball, Color.clear, front);
                bl.bits.Add((t, v, (R() - 0.5f) * 720f, b.radius * (0.32f + 0.34f * R())));
            }
            blasts.Add(bl);
            StepBlast(bl);
        }

        /// Puts a blown-up planet back at once (New Game does this for home, so the flight in has a planet to reach).
        public void Restore(Body b)
        {
            if (b == null || !IsBlownUp(b)) return;
            b.blownAt = -1f;
            b.holder.gameObject.SetActive(true);
            b.holder.localScale = Vector3.one;
        }

        void StepBlasts()
        {
            for (int i = blasts.Count - 1; i >= 0; i--)
            {
                var bl = blasts[i];
                bl.age = clock - bl.body.blownAt;
                if (!IsBlownUp(bl.body) || bl.age > 2.5f) { Clear(bl); blasts.RemoveAt(i); continue; }
                StepBlast(bl);
            }
            foreach (var b in bodies)
            {
                if (!IsBlownUp(b)) continue;
                float since = clock - b.blownAt;
                if (since < GoneFor) continue;
                // Growing back: from a speck to full size.
                float k = Mathf.Clamp01((since - GoneFor) / RegrowFor);
                b.holder.gameObject.SetActive(true);
                b.holder.localScale = Vector3.one * Mathf.Max(0.01f, Mathf.SmoothStep(0f, 1f, k));
                if (k >= 1f) { b.blownAt = -1f; b.holder.localScale = Vector3.one; }
            }
        }

        void StepBlast(Blast bl)
        {
            float age = bl.age, r = bl.body.radius;
            float f = Mathf.Clamp01(age / 0.45f);
            bl.flash.localPosition = bl.at + Vector3.back * 0.05f;
            bl.flash.localScale = Vector3.one * r * (3f + 9f * f);
            MenuArt.Tint(bl.flash, new Color(3.2f, 1.9f, 0.7f, (1f - f) * (1f - f) + 0.15f * (1f - f)));
            float g = Mathf.Clamp01(age / 1.1f);
            bl.ring.localPosition = bl.at;
            bl.ring.localScale = Vector3.one * r * (2f + 14f * Mathf.Sqrt(g));
            MenuArt.Tint(bl.ring, new Color(2.2f, 0.9f, 0.35f, 0.9f * (1f - g)));
            var col = bl.body.color;
            for (int i = 0; i < bl.bits.Count; i++)
            {
                var (t, v, spin, size) = bl.bits[i];
                // They fly out fast and slow down, glowing hot at first, then fade.
                float d = (1f - Mathf.Exp(-age * 2.2f)) / 2.2f;
                t.localPosition = bl.at + v * d;
                t.localScale = Vector3.one * size * (1f - 0.4f * Mathf.Clamp01(age / 2.5f));
                t.localRotation = Quaternion.Euler(0f, 0f, spin * age);
                float hot = Mathf.Clamp01(1f - age / 0.6f);
                var c = Color.Lerp(col * 0.8f, new Color(2.4f, 1.3f, 0.5f), hot);
                c.a = 1f - Mathf.Clamp01((age - 1.2f) / 1.3f);
                MenuArt.Tint(t, c);
            }
        }

        static void Clear(Blast bl)
        {
            if (bl.flash != null) Destroy(bl.flash.gameObject);
            if (bl.ring != null) Destroy(bl.ring.gameObject);
            foreach (var p in bl.bits) if (p.t != null) Destroy(p.t.gameObject);
        }

        static void Destroy(GameObject go)
        {
            if (Application.isPlaying) Object.Destroy(go);
            else Object.DestroyImmediate(go);
        }
        void Update() => Step(Time.deltaTime);
    }
}

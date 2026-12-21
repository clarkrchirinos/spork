using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.Menu
{
    /// The menu's solar system: a glowing sun with five planets going round it on tilted paths, among twinkling
    /// stars, with a belt of rocks between the last two and a comet now and then. The third planet out is home: the
    /// planet drawing's seas and lands, with its pink sky, lit from the sun.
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
        public Transform sun, belt, comet, cometHead;
        /// The sun's ball covers this share of its card (the rest is its light).
        public const float SunFill = 0.2f, SunRadius = 0.8f;
        public float clock;

        /// The planets: name, distance from the sun, size, colour, picture, and where on its path it starts (degrees;
        /// 270 is nearest the camera).
        static readonly (string name, float orbit, float radius, Color color, int look, float start)[] Planets =
        {
            ("Cinder", 1.5f, 0.2f, new Color(0.62f, 0.34f, 0.26f), 0, 30f),
            ("Amber", 2.35f, 0.3f, new Color(0.98f, 0.74f, 0.4f), 1, 160f),
            ("Home", 3.35f, 0.5f, Color.white, 2, 222f),
            ("Coral", 4.3f, 0.29f, new Color(0.9f, 0.48f, 0.44f), 3, 330f),
            ("Giant", 5.7f, 0.74f, new Color(0.6f, 0.76f, 0.98f), 4, 104f),
        };

        /// Each kind of planet's colours: two for its ground, one for its details, and its air.
        static readonly Color[][] Looks =
        {
            new[] { new Color(0.2f, 0.13f, 0.14f), new Color(0.46f, 0.33f, 0.31f), new Color(1f, 0.36f, 0.08f), new Color(1f, 0.4f, 0.15f, 0.25f) },
            new[] { new Color(0.72f, 0.38f, 0.14f), new Color(0.98f, 0.72f, 0.34f), new Color(1f, 0.93f, 0.72f), new Color(1f, 0.72f, 0.36f, 0.6f) },
            null,
            new[] { new Color(0.6f, 0.2f, 0.18f), new Color(0.95f, 0.5f, 0.4f), new Color(1f, 0.94f, 0.92f), new Color(1f, 0.55f, 0.5f, 0.4f) },
            new[] { new Color(0.2f, 0.4f, 0.72f), new Color(0.5f, 0.75f, 0.96f), new Color(0.93f, 0.95f, 1f), new Color(0.5f, 0.78f, 1f, 0.6f) },
        };
        readonly Dictionary<Body, (Material ball, Material path)> mats = new Dictionary<Body, (Material, Material)>();

        public Body Home => bodies[HomeIndex];

        /// Builds it all round this object's position. camPos is the camera's position (the stars go behind, round it).
        public void Build(Material planetMaterial, Material flat, Vector3 camPos, int starCount = 900)
        {
            flatMat = flat;
            PlanetView.AddStars(transform, flat, starCount, camPos - transform.position, 70f, 11, stars, twinkle);

            sun = MenuArt.Card("Sun", transform, Sea.Look("SpaceSun"), null, Color.white, 0);
            sun.localScale = Vector3.one * SunRadius * 2f / SunFill;
            comet = MenuArt.Card("Comet", transform, flat, MenuArt.Trail, new Color(0.7f, 0.9f, 1f, 0.5f), -860);
            cometHead = MenuArt.Card("Comet head", transform, flat, MenuArt.Dot, new Color(1.6f, 1.9f, 2.2f, 1f), -859);

            var plane = Quaternion.Euler(90f - Tilt, 0f, 0f);
            foreach (var p in Planets)
            {
                var b = new Body { name = p.name, orbit = p.orbit, radius = p.radius, angle = p.start, speed = 30f / Mathf.Pow(p.orbit, 1.5f),
                    color = p.look == 2 ? new Color(0.36f, 0.58f, 0.95f) : p.color };
                // The path: a thin circle lying in the tipped plane, so it shows as an oval.
                var line = new Material(Sea.Look("SpacePath")) { name = p.name + " path" };
                line.SetColor("_BaseColor", Color.Lerp(new Color(0.6f, 0.72f, 1f), p.look == 2 ? new Color(1f, 0.6f, 0.85f) : p.color, 0.6f));
                b.path = MenuArt.Card(p.name + " path", transform, line, null, line.GetColor("_BaseColor"), -800);
                b.path.localRotation = plane;
                b.path.localScale = Vector3.one * p.orbit * 2f / 0.985f;

                Material ground = null;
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
                    ground = new Material(Sea.Look("SpaceBody")) { name = p.name };
                    var look = Looks[p.look];
                    ground.SetFloat("_Kind", p.look);
                    ground.SetColor("_A", look[0]);
                    ground.SetColor("_B", look[1]);
                    ground.SetColor("_C", look[2]);
                    ground.SetColor("_Air", look[3]);
                    ground.SetFloat("_Lean", p.look == 4 ? 0.24f : 0.3f);
                    b.ball = MenuArt.Card("Ball", b.holder, ground, null, Color.white, 0);
                    b.ball.localScale = Vector3.one * p.radius * 2f / PlanetView.PlanetFill;
                    // Its right side is turned to the sun: the ball takes its light from there.
                    b.shade = new GameObject("Toward the sun").transform;
                    b.shade.SetParent(b.holder, false);
                    if (p.look == 4)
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
                mats[b] = (ground, line);
                bodies.Add(b);
            }
            // The belt of rocks, between the last two planets.
            var rocks = new Material(Sea.Look("SpacePath")) { name = "Belt" };
            rocks.SetFloat("_Belt", 0.055f);
            belt = MenuArt.Card("Belt", transform, rocks, null, new Color(0.62f, 0.52f, 0.5f, 0.95f), -790);
            belt.localRotation = plane;
            belt.localScale = Vector3.one * 5.15f * 2f;
            Step(0f);
        }

        /// How often a comet passes, and how long it takes to cross (seconds).
        public const float CometEvery = 17f, CometTime = 5f;

        /// The comet: every so often it slides across the sky far behind the planets, each time along another line.
        void StepComet()
        {
            float t = clock + CometEvery - 6f, k = t % CometEvery / CometTime;
            int pass = Mathf.FloorToInt(t / CometEvery);
            bool on = k < 1f;
            comet.gameObject.SetActive(on);
            cometHead.gameObject.SetActive(on);
            if (!on) return;
            float up = Mathf.PerlinNoise(pass * 3.7f + 0.5f, 0.3f), side = pass % 2 == 0 ? 1f : -1f;
            var from = new Vector3(-21f * side, 4f + 8f * up, 18f);
            var dir = new Vector3(side, -0.18f - 0.25f * up, 0f).normalized;
            var at = from + dir * 44f * k;
            float len = 5f, a = Mathf.Sin(k * Mathf.PI);
            cometHead.localPosition = at;
            cometHead.localScale = Vector3.one * 0.5f;
            comet.localPosition = at - dir * len * 0.5f;
            comet.localRotation = Quaternion.LookRotation(Vector3.forward, dir);
            comet.localScale = new Vector3(0.4f, len, 1f);
            MenuArt.Tint(comet, new Color(0.7f, 0.9f, 1f, 0.5f * a));
            MenuArt.Tint(cometHead, new Color(1.6f, 1.9f, 2.2f, a));
        }

        /// One frame, dt seconds long: the planets move along their paths (inner ones faster), turn to the sun's
        /// light, and pass in front of or behind the sun and each other; the stars twinkle.
        public void Step(float dt)
        {
            clock += dt;
            PlanetView.Twinkle(stars, twinkle, clock);
            StepBlasts();
            StepComet();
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
                    SetOrder(b.ringBack, order - 2);
                    SetOrder(b.ringFront, order + 2);
                    // The shade's light side is its right: turn it to face the sun.
                    b.shade.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(toSun.y, toSun.x) * Mathf.Rad2Deg);
                    mats[b].ball.SetVector("_Light", PlanetView.SunFrom(b.shade.localRotation * Vector3.right));
                    mats[b].ball.SetFloat("_Spin", clock * (b.ringBack != null ? 0.12f : 0.07f));
                }
                // The path glows just behind its planet.
                mats[b].path.SetFloat("_Angle", a);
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

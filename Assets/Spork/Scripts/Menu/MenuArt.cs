using System.Collections.Generic;
using Spork.Gameplay;
using UnityEngine;

namespace Spork.Menu
{
    /// The code-made pictures for the menu and the cutscene (stars, glows, the fire trail, splashes, cracks),
    /// and a helper that puts any picture on a flat card. Nobody draws these.
    public static class MenuArt
    {
        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        static readonly Dictionary<(Material, Texture), Material> materials = new Dictionary<(Material, Texture), Material>();
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        /// A flat card showing a picture, drawn in the given order (higher draws on top), tinted by a colour.
        public static Transform Card(string name, Transform parent, Material flat, Texture tex, Color tint, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = FoodSpawner.Quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = For(flat, tex);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingOrder = order;
            Tint(r, tint);
            return go.transform;
        }


        static Mesh grid;

        /// A flat square like the card, but cut into many small squares: big cards (the sea, the sea floor) need it
        /// so the fog, which is worked out at the corners, fades them smoothly with distance.
        public static Mesh Grid
        {
            get
            {
                if (grid != null) return grid;
                const int n = 48;
                var v = new List<Vector3>();
                var uv = new List<Vector2>();
                var tri = new List<int>();
                for (int y = 0; y <= n; y++)
                    for (int x = 0; x <= n; x++)
                    {
                        v.Add(new Vector3(x / (float)n - 0.5f, y / (float)n - 0.5f, 0f));
                        uv.Add(new Vector2(x / (float)n, y / (float)n));
                    }
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        int a = y * (n + 1) + x, b = a + 1, c = a + n + 1, d = c + 1;
                        tri.AddRange(new[] { a, c, b, c, d, b });
                    }
                grid = new Mesh { name = "grid card", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                grid.SetVertices(v);
                grid.SetUVs(0, uv);
                grid.SetTriangles(tri, 0);
                grid.RecalculateNormals();
                grid.RecalculateBounds();
                return grid;
            }
        }

        /// A big flat card cut into small squares (see Grid).
        public static Transform BigCard(string name, Transform parent, Material flat, Texture tex, Color tint, int order)
        {
            var t = Card(name, parent, flat, tex, tint, order);
            t.GetComponent<MeshFilter>().sharedMesh = Grid;
            return t;
        }
        /// One material per base and picture, shared by every card that shows that picture.
        public static Material For(Material flat, Texture tex)
        {
            if (flat == null) return null;
            if (tex == null) return flat;
            if (materials.TryGetValue((flat, tex), out var m) && m != null) return m;
            m = new Material(flat) { name = flat.name + " " + tex.name };
            m.SetTexture("_BaseMap", tex);
            materials[(flat, tex)] = m;
            return m;
        }

        public static void Tint(Renderer r, Color c)
        {
            if (r == null) return;
            var mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColor, c);
            r.SetPropertyBlock(mpb);
        }

        public static void Tint(Transform t, Color c) => Tint(t != null ? t.GetComponent<Renderer>() : null, c);

        static Texture2D Make(string name, int w, int h, System.Func<float, float, Color> px)
        {
            if (textures.TryGetValue(name, out var t) && t != null) return t;
            t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
            var c = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    c[y * w + x] = px((x + 0.5f) / w, (y + 0.5f) / h);
            t.SetPixels(c);
            t.Apply();
            textures[name] = t;
            return t;
        }

        static float R(float u, float v) => Mathf.Sqrt((u * 2f - 1f) * (u * 2f - 1f) + (v * 2f - 1f) * (v * 2f - 1f));

        /// A soft round dot: a star, a glint or a glow.
        public static Texture2D Dot => Make("Dot", 64, 64, (u, v) =>
        {
            float d = R(u, v);
            float core = Mathf.Clamp01(1f - d * 3f), halo = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(core + halo * 0.8f));
        });

        /// A sparkle: a dot with four thin rays, for the far-off glint.
        public static Texture2D Glint => Make("Glint", 128, 128, (u, v) =>
        {
            float x = Mathf.Abs(u * 2f - 1f), y = Mathf.Abs(v * 2f - 1f), d = R(u, v);
            float rays = Mathf.Clamp01(1f - x * 18f) * Mathf.Clamp01(1f - y) + Mathf.Clamp01(1f - y * 18f) * Mathf.Clamp01(1f - x);
            float core = Mathf.Pow(Mathf.Clamp01(1f - d * 1.6f), 3f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(rays * 0.9f + core));
        });

        /// Share of the glow card's width the planet covers (the glow card is this much bigger than the planet).
        public const float GlowScale = 1.3f;

        /// The pink sky round the planet: solid behind the planet, fading out past its edge.
        public static Texture2D SkyGlow => Make("Sky glow", 256, 256, (u, v) =>
        {
            float d = R(u, v), edge = 1f / GlowScale;
            float a = d < edge ? 1f : Mathf.Pow(Mathf.Clamp01(1f - (d - edge) / (1f - edge)), 2.4f);
            return new Color(1f, 1f, 1f, a);
        });

        /// The pink haze on the planet's own edge, drawn over it: clear in the middle, thicker toward the rim.
        public static Texture2D Rim => Make("Rim", 256, 256, (u, v) =>
        {
            float d = R(u, v);
            float k = Mathf.InverseLerp(0.8f, 0.99f, d), a = k * k * Mathf.Clamp01((1f - d) * 60f);
            return new Color(1f, 1f, 1f, a * 0.7f);
        });

        /// The fire trail: bright and wide at the top (the asteroid's end), thin and clear at the bottom.
        public static Texture2D Trail => Make("Trail", 64, 256, (u, v) =>
        {
            float half = 0.08f + 0.42f * Mathf.Pow(v, 0.7f);
            float x = Mathf.Abs(u - 0.5f) / half;
            float a = Mathf.Clamp01(1f - x * x) * Mathf.Pow(v, 1.4f);
            return new Color(1f, 1f, 1f, a);
        });

        /// A top-to-bottom gradient (for the sky behind the sea).
        public static Texture2D Gradient(Color top, Color bottom) => Make("Gradient " + top + bottom, 4, 128, (u, v) => Color.Lerp(bottom, top, v));

        public static Texture2D White => Make("White", 4, 4, (u, v) => Color.white);

        /// A low, soft hill shape for the purple land on the horizon.
        public static Texture2D Hill => Make("Hill", 256, 64, (u, v) =>
        {
            float x = u * 2f - 1f;
            float top = Mathf.Sqrt(Mathf.Clamp01(1f - x * x)) * (0.85f + 0.15f * Mathf.Sin(u * 19f));
            float a = Mathf.Clamp01((top - v) * 40f);
            return new Color(1f, 1f, 1f, a);
        });

        /// A ring of white water, flat on the sea after the splash.
        public static Texture2D Ring => Make("Ring", 128, 128, (u, v) =>
        {
            float d = R(u, v);
            float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.82f) / 0.12f);
            return new Color(1f, 1f, 1f, a * a);
        });

        /// The column of water thrown up by the impact: a soft upright plume.
        public static Texture2D Plume => Make("Plume", 128, 256, (u, v) =>
        {
            float half = 0.5f * (1f - v * 0.55f);
            float x = Mathf.Abs(u - 0.5f) / Mathf.Max(0.01f, half);
            // Soft, cloudy lumps of spray (no stripes), thickest in the middle and thinning to a misty top.
            float lumps = 0.82f + 0.18f * Mathf.Sin(u * 9f + Mathf.Sin(v * 6f) * 1.3f) * Mathf.Sin(v * 7f - u * 4f);
            float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(1f - x * x)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - v) * 2.5f)) * lumps;
            return new Color(1f, 1f, 1f, Mathf.Clamp01(a));
        });

        /// Glowing cracks across the asteroid: jagged lines from the middle out, in a round area like the rock.
        public static Texture2D Cracks => Make("Cracks", 256, 256, (u, v) =>
        {
            var p = new Vector2(u * 2f - 1f, v * 2f - 1f);
            float best = 9f;
            var rng = new System.Random(5);
            for (int k = 0; k < 6; k++)
            {
                float ang = k * Mathf.PI * 2f / 6f + (float)rng.NextDouble() * 0.6f;
                var a = new Vector2(0.05f, -0.04f);
                for (int s = 1; s <= 4; s++)
                {
                    ang += ((float)rng.NextDouble() - 0.5f) * 0.9f;
                    var b = a + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 0.19f;
                    best = Mathf.Min(best, SegmentDistance(p, a, b) / (1.2f - s * 0.18f));
                    a = b;
                }
            }
            float line = Mathf.Clamp01(1f - best / 0.022f), halo = Mathf.Clamp01(1f - best / 0.09f) * 0.35f;
            float inside = Mathf.Clamp01((0.74f - p.magnitude) * 20f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(line + halo) * inside);
        });


        /// The low crown of water round the foot of the splash: a wide, soft-sided spray with a spiky top edge.
        public static Texture2D Crown => Make("Crown", 256, 128, (u, v) =>
        {
            float x = u * 2f - 1f;
            float spikes = Mathf.Pow(Mathf.Abs(Mathf.Sin(x * 11f + 0.4f)), 3f) * (0.65f + 0.35f * Mathf.Sin(x * 4.3f + 1.7f));
            float top = (0.45f + 0.45f * spikes) * (1f - x * x * 0.6f);
            float a = Mathf.Clamp01((top - v) * 18f) * Mathf.Clamp01((1f - Mathf.Abs(x)) * 3.5f) * (0.55f + 0.45f * v / Mathf.Max(0.05f, top)) * Mathf.SmoothStep(0f, 1f, v / 0.3f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(a));
        });
        /// A puff of dust: a soft, lumpy cloud, thickest in the middle, with a wobbly edge and a slightly darker underside.
        public static Texture2D Dust => Make("Dust", 128, 128, (u, v) =>
        {
            float x = u * 2f - 1f, y = v * 2f - 1f;
            float ang = Mathf.Atan2(y, x), d = Mathf.Sqrt(x * x + y * y);
            // A wobbly edge: bumps of a few sizes round the rim.
            float edge = 0.72f + 0.1f * Mathf.Sin(ang * 3f + 0.7f) + 0.07f * Mathf.Sin(ang * 5f + 2.1f) + 0.05f * Mathf.Sin(ang * 9f + 4f);
            float a = Mathf.Pow(Mathf.Clamp01(1f - d / edge), 1.3f);
            // Lumps inside, so it looks billowy rather than smooth.
            float lumps = 0.8f + 0.2f * Mathf.Sin(x * 7f + Mathf.Sin(y * 5f) * 1.5f) * Mathf.Sin(y * 6f + x * 2f);
            float light = Mathf.Lerp(0.82f, 1.08f, v);
            return new Color(light, light, light, Mathf.Clamp01(a * lumps * 1.15f));
        });

        /// A plain round planet: a disc with a soft edge and faint blotches, tinted to the planet's colour.
        public static Texture2D Ball => Make("Ball", 128, 128, (u, v) =>
        {
            float d = R(u, v);
            float blot = 0.88f + 0.12f * Mathf.Sin(u * 23f + Mathf.Sin(v * 17f) * 2f) * Mathf.Sin(v * 19f + u * 5f);
            return new Color(blot, blot, blot, Mathf.Clamp01((0.98f - d) * 40f));
        });

        /// A big gas planet: soft stripes across a disc.
        public static Texture2D Bands => Make("Bands", 128, 128, (u, v) =>
        {
            float d = R(u, v), y = v * 2f - 1f;
            float s = 0.78f + 0.22f * Mathf.Sin(y * 13f + Mathf.Sin(u * 9f) * 0.4f) + 0.08f * Mathf.Sin(y * 31f);
            return new Color(s, s * 0.97f, s * 0.92f, Mathf.Clamp01((0.98f - d) * 40f));
        });

        /// The night side of a planet: dark on the left half, fading across the middle (turn it to face away from the sun).
        public static Texture2D Shade => Make("Shade", 128, 128, (u, v) =>
        {
            float d = R(u, v), x = u * 2f - 1f;
            float night = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, -0.3f, x));
            return new Color(0f, 0f, 0f, 0.9f * night * Mathf.Clamp01((0.985f - d) * 40f));
        });

        /// A thin circle: a planet's path round the sun (squashed into an oval, it looks tilted).
        public static Texture2D Orbit => Make("Orbit", 512, 512, (u, v) =>
        {
            float d = R(u, v);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(1f - Mathf.Abs(d - 0.985f) * 220f));
        });

        /// A planet's ring, cut in two: the back half (top) is drawn behind the planet, the front half over it.
        public static Texture2D RingBack => Make("Ring back", 256, 256, (u, v) => HalfRing(u, v, v >= 0.5f));
        public static Texture2D RingFront => Make("Ring front", 256, 256, (u, v) => HalfRing(u, v, v < 0.5f));

        static Color HalfRing(float u, float v, bool keep)
        {
            float d = R(u, v);
            float a = Mathf.Clamp01((d - 0.58f) * 60f) * Mathf.Clamp01((0.97f - d) * 60f) * (0.7f + 0.3f * Mathf.Sin(d * 70f));
            return new Color(1f, 1f, 1f, keep ? a : 0f);
        }

        public static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude;
        }

        /// Turns a card to face the camera, with a turn round the view direction (degrees).
        public static void Face(Transform t, Camera cam, float spin = 0f)
        {
            if (t != null && cam != null) t.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, spin);
        }

        /// Stretches a card into a streak from tail to head, facing the camera (its top is the head end). The tail is
        /// first slid along its line of sight to the head's distance, so the streak lies flat across the view: on screen
        /// it starts exactly at the head and runs straight back along the path, even when the path points toward or
        /// away from the camera.
        public static void Streak(Transform t, Vector3 head, Vector3 tail, float width, Camera cam)
        {
            if (t == null || cam == null) return;
            var eye = cam.transform.position;
            var look = cam.transform.forward;
            float dHead = Vector3.Dot(head - eye, look), dTail = Vector3.Dot(tail - eye, look);
            if (dHead > 0.01f && dTail > 0.01f) tail = eye + (tail - eye) * (dHead / dTail);
            var mid = (head + tail) * 0.5f;
            var along = head - tail;
            float len = along.magnitude;
            // Facing straight along the view, so the card lies in the same flat slice as the head and the slid tail.
            var fwd = look;
            var up = len > 1e-4f ? along / len : Vector3.up;
            up = Vector3.ProjectOnPlane(up, fwd);
            if (up.sqrMagnitude < 1e-6f) up = cam.transform.up;
            t.SetPositionAndRotation(mid, Quaternion.LookRotation(fwd, up.normalized));
            t.localScale = new Vector3(width, Mathf.Max(0.01f, len), 1f);
        }
    }
}

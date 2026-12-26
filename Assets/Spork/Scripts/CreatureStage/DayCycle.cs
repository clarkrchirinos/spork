using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.CreatureStage
{
    /// The time of day on the island: a long day, a golden evening, a moonlit night (never too dark to play) with fireflies
    /// round the player, and a pink dawn. It changes the sun, the sky, the haze and the soft light from all round.
    public class DayCycle : MonoBehaviour
    {
        /// How long a whole day and night takes (seconds), and the time (0..1) it is when the stage starts.
        public const float DayLength = 780f, StartAt = 0.05f;
        /// The time of the golden evening, and the middle of the night.
        public const float SunsetAt = 0.58f, MidnightAt = 0.76f, DawnAt = 0.93f;
        public const int Fireflies = 26;
        public static readonly Color FireflyColor = new Color(1.5f, 1.6f, 0.6f);

        /// The time of day, 0..1.
        public float time = StartAt;
        public Light sun;
        /// How much darker than usual the night is here (0..1), for a stage with many lights of its own.
        public float deep;
        public readonly List<Transform> flies = new List<Transform>();
        Camera cam;
        float clock;
        /// How high the ground or the water is (another stage may have more than one island).
        public System.Func<float, float, float> top = (x, z) => Mathf.Max(Island.Height(x, z), Island.WaterY(x, z));

        struct Look
        {
            public float at, pitch, strength;
            public Color sun, sky, haze, up, side, down, top;
        }

        static Color C(float r, float g, float b) => new Color(r, g, b);
        Look[] looks;

        public void Init(Camera c, Material glow)
        {
            cam = c;
            // (There may be fires already: only the sun shines from one side on everything.)
            sun = System.Array.Find(FindObjectsByType<Light>(FindObjectsSortMode.None), l => l.type == LightType.Directional);
            if (sun != null) sun.shadowStrength = 0.9f;
            // A strong warm sun that isn't too high, and blue light from the sky in the shade.
            var noon = new Look
            {
                pitch = 28f, strength = 1.9f, sun = C(1f, 0.89f, 0.68f),
                sky = Island.Sky, haze = Island.Haze, top = C(0.1f, 0.33f, 0.76f),
                up = C(0.5f, 0.66f, 0.96f), side = C(0.48f, 0.52f, 0.66f), down = C(0.34f, 0.28f, 0.3f)
            };
            var gold = new Look
            {
                pitch = 17f, strength = 1.7f, sun = C(1f, 0.62f, 0.3f), sky = C(0.9f, 0.58f, 0.5f), haze = C(0.98f, 0.76f, 0.62f),
                top = C(0.26f, 0.3f, 0.62f), up = C(0.72f, 0.6f, 0.72f), side = C(0.66f, 0.5f, 0.5f), down = C(0.32f, 0.24f, 0.28f)
            };
            var night = new Look
            {
                pitch = 24f, strength = 1.5f, sun = C(0.62f, 0.82f, 1f), sky = C(0.13f, 0.16f, 0.34f), haze = C(0.2f, 0.24f, 0.44f),
                top = C(0.05f, 0.06f, 0.18f), up = C(0.4f, 0.46f, 0.72f), side = C(0.32f, 0.34f, 0.54f), down = C(0.18f, 0.18f, 0.3f)
            };
            var dawn = new Look
            {
                pitch = 20f, strength = 1.05f, sun = C(1f, 0.78f, 0.7f), sky = C(0.9f, 0.72f, 0.8f), haze = C(0.94f, 0.8f, 0.84f),
                top = C(0.46f, 0.52f, 0.82f), up = C(0.66f, 0.64f, 0.78f), side = C(0.58f, 0.5f, 0.58f), down = C(0.3f, 0.25f, 0.3f)
            };
            Look At(Look l, float t) { l.at = t; return l; }
            looks = new[]
            {
                At(noon, 0f), At(noon, 0.46f), At(gold, 0.55f), At(gold, 0.61f), At(night, 0.68f), At(night, 0.86f), At(dawn, 0.93f), At(noon, 1f)
            };

            for (int i = 0; i < Fireflies; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                g.name = "firefly";
                CellAssets.Kill(g.GetComponent<Collider>());
                g.transform.SetParent(transform, false);
                var r = g.GetComponent<Renderer>();
                r.sharedMaterial = glow;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                CellAssets.Tint(r, FireflyColor);
                g.SetActive(false);
                flies.Add(g.transform);
            }
            Apply();
        }

        /// How much it is night, 0..1.
        public float Night => NightAt(time);
        static float NightAt(float t) => Mathf.Min(Mathf.InverseLerp(0.63f, 0.69f, t), 1f - Mathf.InverseLerp(0.85f, 0.91f, t));

        /// Time passes (only while walking about).
        public void Step(float dt, Vector3 player)
        {
            clock += dt;
            time = Mathf.Repeat(time + dt / DayLength, 1f);
            Apply();
            float night = Night;
            for (int i = 0; i < flies.Count; i++)
            {
                var f = flies[i];
                if (f.gameObject.activeSelf != night > 0.02f) f.gameObject.SetActive(night > 0.02f);
                if (night <= 0.02f) continue;
                // Each has its own patch of ground (a square that comes round again as the player walks), and drifts about in it.
                const float field = 34f;
                float bx = Mathf.Repeat(i * 7.13f - player.x, field) - field * 0.5f + player.x, bz = Mathf.Repeat(i * 12.71f - player.z, field) - field * 0.5f + player.z;
                float x = bx + Mathf.Sin(clock * 0.5f + i * 1.7f) * 1.6f, z = bz + Mathf.Cos(clock * 0.43f + i * 2.3f) * 1.6f;
                float y = top(x, z) + 1.1f + Mathf.Sin(clock * 0.8f + i) * 0.6f;
                f.position = new Vector3(x, y, z);
                // They blink slowly, each in its own time.
                f.localScale = Vector3.one * (0.09f * night * (0.35f + 0.65f * Mathf.Clamp01(0.5f + Mathf.Sin(clock * 1.6f + i * 2.1f))));
            }
        }

        /// Sets the light for the time it is.
        public void Apply() => Apply(time);

        /// Bright daylight, without changing what time it is (for the editor).
        public void Noon()
        {
            Apply(0f);
            HideFlies();
        }

        /// The light of some other time (for the ending on the hilltop), without changing what time it is.
        public void Show(float t)
        {
            Apply(t);
            HideFlies();
        }

        void HideFlies()
        {
            foreach (var f in flies) if (f.gameObject.activeSelf) f.gameObject.SetActive(false);
        }

        void Apply(float t)
        {
            if (looks == null) return;
            int i = 0;
            while (i < looks.Length - 2 && t >= looks[i + 1].at) i++;
            var a = looks[i];
            var b = looks[i + 1];
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a.at, b.at, t));
            float dim = 1f - deep * NightAt(t);
            if (sun != null)
            {
                var e = sun.transform.eulerAngles;
                sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(a.pitch, b.pitch, k), e.y, 0f);
                sun.color = Color.Lerp(a.sun, b.sun, k);
                sun.intensity = Mathf.Lerp(a.strength, b.strength, k) * dim;
            }
            var air = Island.Land.air;
            RenderSettings.fogColor = Color.Lerp(a.haze, b.haze, k) * air;
            RenderSettings.ambientSkyColor = Color.Lerp(a.up, b.up, k) * dim;
            RenderSettings.ambientEquatorColor = Color.Lerp(a.side, b.side, k) * dim;
            RenderSettings.ambientGroundColor = Color.Lerp(a.down, b.down, k) * dim;
            if (cam != null) cam.backgroundColor = Color.Lerp(a.sky, b.sky, k) * air;
            LandLook.Air(RenderSettings.fogColor, Color.Lerp(a.sky, b.sky, k) * air, Color.Lerp(a.top, b.top, k), sun, NightAt(t));
        }
    }
}

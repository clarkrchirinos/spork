using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.SpaceStage
{
    /// The sky over the place where you stand: the colors of its air, its sun, its neighbors and its ring where they really are, and what floats in
    /// the air. The pilot always comes down on the side where it is day.
    public class SiteSky : MonoBehaviour
    {
        /// The sun stands at least and at most so high (degrees) where one lands.
        public const float Lowest = 27f, Highest = 62f;

        public PlanetPlan plan;
        /// Which way is up there, seen from space; and from space's directions to the ones on the ground.
        public Vector3 up;
        public Quaternion toSite;
        Material sky, specks;
        Transform weather;
        Camera cam;
        Star star;
        Light sun;
        Vector3 toSun;

        /// The spot under the ship, or the nearest one where the sun stands well.
        public static Vector3 Up(PlanetPlan p, Vector3 ship)
        {
            Vector3 up = (ship - p.at).normalized, sun = -p.at.normalized;
            float high = 90f - Vector3.Angle(up, sun), want = Mathf.Clamp(high, Mathf.Lerp(Lowest, 9f, p.dusk), Mathf.Lerp(Highest, 13f, p.dusk));
            var side = Vector3.ProjectOnPlane(up, sun);
            if (side.sqrMagnitude < 1e-4f) side = Vector3.ProjectOnPlane(Vector3.up, sun);
            return Quaternion.AngleAxis(90f - want, Vector3.Cross(sun, side.normalized)) * sun;
        }

        public static SiteSky Make(PlanetPlan p, Star star, Vector3 up, Light sun, Camera cam)
        {
            var s = new GameObject("Sky of " + p.name).AddComponent<SiteSky>();
            (s.plan, s.up, s.cam) = (p, up, cam);
            var ahead = Vector3.ProjectOnPlane(Mathf.Abs(up.y) < 0.95f ? Vector3.up : Vector3.forward, up).normalized;
            // (The sun shines on the side of the ship that one sees, and on whoever walks out of it.)
            var toSun = -p.at.normalized;
            var flat = Vector3.ProjectOnPlane(toSun, up).normalized;
            if (flat.sqrMagnitude > 0.5f) ahead = Quaternion.AngleAxis(-165f, up) * flat;
            s.toSite = Quaternion.Inverse(Quaternion.LookRotation(ahead, up));
            (s.star, s.sun, s.toSun) = (star, sun, s.toSite * toSun);
            s.sky = new Material(Sea.Look("SiteSky")) { name = "sky of " + p.name, hideFlags = HideFlags.DontSave };
            s.Again();
            s.Weather();
            return s;
        }

        /// The planet has changed: its light and its air are as they are now.
        public void Again()
        {
            Again_();
            if (dread <= 0f) return;
            // A giant is near: the day dies, and what is left of the light is red.
            sun.intensity *= 1f - 0.72f * dread;
            float dim = 1f - 0.5f * dread;
            (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor) = (RenderSettings.ambientSkyColor * dim, RenderSettings.ambientEquatorColor * dim, RenderSettings.ambientGroundColor * dim);
            var black = new Color(0.045f, 0.018f, 0.032f);
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, black * 1.8f, 0.85f * dread);
            sky.SetColor("_Cloud", Color.Lerp(sky.GetColor("_Cloud"), new Color(black.r, black.g, black.b, 0.9f), 0.85f * dread));
            LandLook.Air(Color.Lerp(air_.low, black * 1.8f, 0.85f * dread), Color.Lerp(air_.mid, black, 0.85f * dread), Color.Lerp(air_.deep, black * 0.5f, 0.85f * dread), sun, 0f);
        }
        /// How dark a giant makes the day (0..1).
        public float dread;
        (Color low, Color mid, Color deep) air_;
        void Air(Color low, Color mid, Color deep) { air_ = (low, mid, deep); LandLook.Air(low, mid, deep, sun, 0f); }
        void Again_()
        {
            Lights(star, toSun, sun);
            Paint(star);
            Felted();
            if (gloom <= 0f) return;
            // Rain: hardly any sun, and gray air that comes near.
            sun.intensity *= 1f - 0.62f * gloom;
            float dim = 1f - 0.3f * gloom;
            (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor) = (RenderSettings.ambientSkyColor * dim, RenderSettings.ambientEquatorColor * dim, RenderSettings.ambientGroundColor * dim);
            var gray = Color.Lerp(plan.sky, new Color(0.62f, 0.68f, 0.76f), 0.65f) * 0.72f;
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, gray, gloom);
            RenderSettings.fogEndDistance = Mathf.Lerp(RenderSettings.fogEndDistance, 420f, gloom);
            RenderSettings.fogStartDistance = Mathf.Lerp(RenderSettings.fogStartDistance, 25f, gloom);
            Air(RenderSettings.fogColor, Color.Lerp(plan.sky, gray * 0.9f, gloom), gray * 0.7f);
            sky.SetColor("_Cloud", new Color(gray.r, gray.g, gray.b, Mathf.Lerp(plan.cloud.a, 0.95f, gloom)));
        }
        /// Where the Smother lies thick, the light is dim and gray, and the air full of its threads.
        void Felted()
        {
            float k = Mathf.Clamp01((plan.felt - 1.5f) / 3.5f);
            if (k <= 0f) return;
            var gray = Color.Lerp(plan.sky, new Color(0.4f, 0.41f, 0.45f), 0.8f) * 0.7f;
            sun.intensity *= 1f - 0.3f * k;
            sun.color = Color.Lerp(sun.color, new Color(0.88f, 0.92f, 1f), 0.5f * k);
            RenderSettings.fog = true;
            RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, gray, 0.8f * k);
            RenderSettings.fogEndDistance = Mathf.Lerp(RenderSettings.fogEndDistance, 620f, k);
            RenderSettings.fogStartDistance = Mathf.Lerp(RenderSettings.fogStartDistance, 40f, k);
            Air(RenderSettings.fogColor, Color.Lerp(plan.sky, gray * 0.8f, 0.8f * k), Color.Lerp(plan.sky * 0.6f, gray * 0.45f, 0.8f * k));
            sky.SetColor("_Cloud", new Color(gray.r, gray.g, gray.b, Mathf.Lerp(plan.cloud.a, 0.75f, k)));
        }
        /// How much the clouds hang over the land (0..1), while it rains.
        public float gloom;

        void Lights(Star star, Vector3 to, Light sun)
        {
            float air = plan.air;
            sun.transform.rotation = Quaternion.LookRotation(-to);
            var s = plan.sky;
            // (Its light takes on a little of the air's color.)
            sun.color = Color.Lerp(star.light, Color.Lerp(star.light, s, 0.35f), air * 0.6f);
            float late = plan.dusk;
            // (Low, it is as warm as a fire.)
            sun.color = Color.Lerp(sun.color, sun.color * new Color(1.15f, 0.68f, 0.44f), late * 0.85f);
            sun.intensity = Mathf.Lerp(2f, 1.75f, air) * Mathf.Lerp(1f, 0.8f, late);
            sun.shadowStrength = Mathf.Lerp(0.97f, 0.88f, air);
            Color.RGBToHSV(s, out float h, out float sat, out float v);
            var deep = Color.HSVToRGB(h, Mathf.Clamp01(sat * 1.35f + 0.1f), v * 0.5f);
            Color low = Color.Lerp(s, Color.white, 0.42f), mid = Color.Lerp(s, deep, 0.25f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            var bounce = Color.Lerp(plan.mid, plan.high, 0.3f) * Mathf.Lerp(0.3f, 0.42f, air);
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.34f, 0.35f, 0.48f), Color.Lerp(s, Color.white, 0.2f) * 0.8f, Mathf.Clamp01(air * 1.3f));
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.36f, 0.35f, 0.42f), low * 0.62f, Mathf.Clamp01(air * 1.3f));
            RenderSettings.ambientGroundColor = bounce;
            if (late > 0f)
            {
                float dim = Mathf.Lerp(1f, plan.kind == PlanetKind.Glow ? 1.7f : 1.1f, late);
                (RenderSettings.ambientSkyColor, RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor) = (RenderSettings.ambientSkyColor * dim, RenderSettings.ambientEquatorColor * dim, bounce * dim);
                (low, mid, deep) = (Color.Lerp(low, new Color(1f, 0.6f, 0.42f) * 0.85f, late * 0.6f), Color.Lerp(mid, mid * 0.6f, late), deep * Mathf.Lerp(1f, 0.45f, late));
            }
            RenderSettings.fog = air > 0.05f;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = Mathf.Lerp(700f, 190f, air) * Mathf.Lerp(1f, 0.12f, plan.mist);
            RenderSettings.fogEndDistance = Mathf.Lerp(2600f, 1150f, air) * Mathf.Lerp(1f, 0.34f, plan.mist);
            RenderSettings.fogColor = low;
            Air(low, mid, deep);
        }

        /// The air's thickness, for the light (see SkyLight.air).
        public Vector4 Haze => new Vector4(0.72f * Mathf.Clamp01(plan.air * 1.1f), Mathf.Lerp(420f, 170f, plan.air), 46f, 0f);
        /// How strong the sunbeams and all light from round about are.
        public Vector2 Sunlight => new Vector2(1.45f, Mathf.Lerp(1f, 1.3f, plan.air));

        void Paint(Star star)
        {
            sky.SetFloat("_Air", plan.air);
            sky.SetColor("_Cloud", new Color(plan.cloud.r, plan.cloud.g, plan.cloud.b, plan.kind == PlanetKind.Storm ? 0.75f : plan.cloud.a));
            sky.SetFloat("_Late", plan.dusk);
            // (Curtains of light hang over the cold planets, and wherever it is late.)
            float veils = plan.kind == PlanetKind.Ice ? 0.9f : plan.kind == PlanetKind.Glow ? 0.8f : plan.dusk > 0.5f && ((int)(plan.seed.x * 10f) & 1) == 0 ? 0.7f : 0f;
            var light = plan.kind == PlanetKind.Glow ? plan.glow : Color.HSVToRGB(Mathf.Repeat(plan.seed.y * 0.37f, 1f), 0.75f, 1f);
            sky.SetVector("_Veils", new Vector4(light.r, light.g, light.b, veils));
            float far = plan.at.magnitude;
            sky.SetVector("_Sun", new Vector4(Mathf.Cos(Mathf.Clamp(star.radius / far * 0.42f, 0.025f, 0.13f)), 1f, 0f, 0f));
            if (plan.ringTo > 0f)
            {
                var n = toSite * (Quaternion.Euler(plan.lean, 0f, plan.lean * 0.6f) * Vector3.up);
                sky.SetVector("_RingUp", new Vector4(n.x, n.y, n.z, plan.ringFrom));
                Color a = plan.ringOne.linear, b = plan.ringTwo;
                sky.SetVector("_RingOne", new Vector4(a.r, a.g, a.b, plan.ringTo));
                sky.SetColor("_RingTwo", b);
            }
            // The biggest neighbors, where they stand.
            var here = plan.at + up * plan.radius;
            var all = new List<PlanetPlan>(star.planets);
            all.Remove(plan);
            all.Sort((a, b) => (b.radius / (b.at - here).magnitude).CompareTo(a.radius / (a.at - here).magnitude));
            var arrays = new[] { new Vector4[6], new Vector4[6], new Vector4[6], new Vector4[6] };
            int many = Mathf.Min(6, all.Count);
            for (int i = 0; i < many; i++)
            {
                var p = all[i];
                var to = p.at - here;
                Vector3 d = toSite * to.normalized;
                float big = Mathf.Max(0.006f, Mathf.Asin(Mathf.Min(0.99f, p.radius / to.magnitude)));
                Color a = (p.home ? p.mid * 0.8f : p.low).linear, b = (p.home ? p.high : Color.Lerp(p.mid, p.high, 0.6f)).linear, c = p.sky.linear;
                arrays[0][i] = new Vector4(d.x, d.y, d.z, big);
                arrays[1][i] = new Vector4(a.r, a.g, a.b, p.home ? 0.5f : p.sea.a);
                arrays[2][i] = new Vector4(b.r, b.g, b.b, p.air);
                arrays[3][i] = new Vector4(c.r, c.g, c.b, p.index * 0.13f + 0.05f);
            }
            sky.SetVectorArray("_Near", arrays[0]);
            sky.SetVectorArray("_NearA", arrays[1]);
            sky.SetVectorArray("_NearB", arrays[2]);
            sky.SetVectorArray("_NearC", arrays[3]);
            sky.SetFloat("_Count", many);
            RenderSettings.skybox = sky;
        }

        /// What floats in the air: snow, sand, embers, spores, or nothing.
        void Weather()
        {
            // (Color, smallest and biggest, how fast it rises, how much it drifts, how wide the box is.)
            (Color c, float small, float big, float rise, float drift, float box, int many)? w = plan.kind switch
            {
                PlanetKind.Ice => (new Color(1f, 1f, 1f, 0.85f), 0.012f, 0.045f, -0.85f, 1.3f, 26f, 900),
                PlanetKind.Desert => (new Color(plan.high.r, plan.high.g, plan.high.b, 0.45f), 0.008f, 0.03f, -0.05f, 3.2f, 26f, 500),
                PlanetKind.Ash => (new Color(3.4f, 0.9f, 0.22f, 0.9f), 0.01f, 0.03f, 0.55f, 1.6f, 30f, 330),
                PlanetKind.Moss => (new Color(1.5f, 1.7f, 0.7f, 0.75f), 0.015f, 0.05f, 0.12f, 1.8f, 28f, 420),
                PlanetKind.Reef => (new Color(1f, 1f, 1f, 0.5f), 0.02f, 0.09f, 0.35f, 1f, 30f, 200),
                PlanetKind.Salt => (new Color(1f, 0.95f, 0.93f, 0.6f), 0.007f, 0.022f, 0.04f, 2.2f, 24f, 420),
                PlanetKind.Amber => (new Color(2f, 1.2f, 0.4f, 0.7f), 0.012f, 0.04f, 0.08f, 1.2f, 28f, 300),
                PlanetKind.Storm => (new Color(1f, 0.95f, 0.88f, 0.5f), 0.012f, 0.05f, -0.4f, 4.5f, 30f, 600),
                PlanetKind.Glow => (new Color(plan.glow.r * 1.5f, plan.glow.g * 1.5f, plan.glow.b * 1.5f, 0.9f), 0.014f, 0.05f, 0.16f, 0.9f, 30f, 560),
                PlanetKind.Bloom => (new Color(plan.high.r, plan.high.g, plan.high.b, 0.95f), 0.025f, 0.065f, -0.4f, 1.9f, 28f, 420),
                PlanetKind.Marsh => (new Color(1.7f, 1.6f, 0.5f, 0.8f), 0.012f, 0.035f, 0.08f, 0.9f, 28f, 260),
                PlanetKind.Spring => (new Color(1f, 1f, 1f, 0.35f), 0.03f, 0.11f, 0.8f, 0.8f, 30f, 260),
                PlanetKind.Rust => (new Color(0.75f, 0.36f, 0.18f, 0.75f), 0.01f, 0.034f, -0.12f, 3.4f, 26f, 460),
                PlanetKind.Marble => (new Color(1f, 0.98f, 0.92f, 0.5f), 0.006f, 0.018f, 0.03f, 0.8f, 24f, 260),
                _ => null,
            };
            // (No snow where it is warm, no embers where the fire has gone out; and where your seeds came up, something of them floats about.)
            if (plan.kind == PlanetKind.Ice && plan.warmth > 0.3f || plan.kind == PlanetKind.Ash && plan.warmth < 0.8f) w = null;
            if (plan.green > 0.5f) w = (new Color(plan.high.r * 1.3f, plan.high.g * 1.3f, plan.high.b * 1.1f, 0.8f), 0.013f, 0.042f, 0.09f, 1.5f, 28f, 340);
            // (Where the Smother lies thick, only black flakes of it float about.)
            if (plan.felt > 2 && plan.lair != Lair.Wastes) w = (new Color(0.012f, 0.012f, 0.016f, 0.8f), 0.012f, 0.045f, -0.06f, 1.1f, 28f, 260);
            if (!(w is var (c, small, big, rise, drift, box, many))) return;
            weather = Sea.Specks(transform, "LandMotes", many, box, 5 + (int)plan.kind);
            specks = new Material(Sea.Look("LandMotes")) { name = "weather", hideFlags = HideFlags.DontSave };
            specks.SetColor("_BaseColor", c);
            specks.SetVector("_Box", new Vector4(box, box * 0.5f, box, 0f));
            specks.SetVector("_Size", new Vector4(small, big, 0f, 0f));
            specks.SetFloat("_Rise", rise);
            specks.SetFloat("_Drift", drift);
            specks.SetFloat("_Bubble", plan.kind == PlanetKind.Reef ? 1f : 0f);
            weather.GetComponent<MeshRenderer>().sharedMaterial = specks;
        }

        public void Step() { if (weather != null) weather.position = cam.transform.position; }

        void OnDestroy()
        {
            if (sky != null) CellAssets.Kill(sky);
            if (specks != null) CellAssets.Kill(specks);
        }
    }
}

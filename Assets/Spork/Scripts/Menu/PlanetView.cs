using System.Collections.Generic;
using UnityEngine;

namespace Spork.Menu
{
    /// The planet in space: the planet drawing turning slowly, a soft pink sky glowing round its edge, and a field
    /// of twinkling stars. The menu shows it behind the buttons, and the cutscene starts on it.
    public class PlanetView : MonoBehaviour
    {
        /// How fast the planet turns (degrees a second).
        public const float Spin = 3f;
        public static readonly Color Sky = new Color(1f, 0.56f, 0.8f, 0.95f), Haze = new Color(1f, 0.7f, 0.88f, 1f);

        public Transform planet, glow, rim;
        public readonly List<Transform> stars = new List<Transform>();
        public float radius;
        /// How far the planet has turned so far (degrees).
        public float turned;
        public float clock;

        Material planetMat;
        Vector4 lightDir;
        readonly List<(float size, float phase, float speed)> twinkle = new List<(float size, float phase, float speed)>();

        /// Builds the planet (radius in world units) at this object's position, with stars scattered on a sphere of
        /// starDistance round starCentre (in this object's space), all on the side in front of the camera looking down +z.
        public void Build(Material planetMaterial, Material flat, float planetRadius, int starCount, Vector3 starCentre, float starDistance, int seed = 11)
        {
            radius = planetRadius;
            // Each planet gets its own copy of the material, so its light can stay put while the drawing turns.
            planetMat = planetMaterial != null ? new Material(planetMaterial) { name = "Planet (turning)" } : null;
            lightDir = planetMat != null && planetMat.HasProperty("_LightDir") ? planetMat.GetVector("_LightDir") : new Vector4(-0.55f, 0.7f, 0f, 0f);

            glow = MenuArt.Card("Sky glow", transform, flat, MenuArt.SkyGlow, Sky, -50);
            glow.localPosition = new Vector3(0f, 0f, radius * 0.02f);
            glow.localScale = Vector3.one * radius * 2f * MenuArt.GlowScale;

            planet = new GameObject("Planet").transform;
            planet.SetParent(transform, false);
            planet.gameObject.AddComponent<MeshFilter>().sharedMesh = Gameplay.FoodSpawner.Quad;
            var r = planet.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = planetMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingOrder = -40;
            // The drawing's circle fills most of its square; scale so that circle is the planet's size.
            planet.localScale = Vector3.one * radius * 2f / PlanetFill;

            rim = MenuArt.Card("Pink haze", transform, flat, MenuArt.Rim, Haze, -30);
            rim.localPosition = new Vector3(0f, 0f, -radius * 0.01f);
            rim.localScale = Vector3.one * radius * 2f;

            AddStars(transform, flat, starCount, starCentre, starDistance, seed, stars, twinkle);
            Step(0f);
        }

        /// The planet's circle in its drawing covers this share of the square (the rough pictures are drawn that way).
        public const float PlanetFill = 0.9f;

        /// Set when something else steps the view (the cutscene), so it does not also step itself.
        public bool manual;

        void Update()
        {
            if (!manual) Step(Time.deltaTime);
        }

        /// One frame, dt seconds long: the planet turns a little and the stars twinkle.
        public void Step(float dt)
        {
            clock += dt;
            turned = (turned + Spin * dt) % 360f;
            if (planet != null) planet.localRotation = Quaternion.Euler(0f, 0f, turned);
            // The drawing turns, but its light stays at the top left: turn the light the other way in the drawing's own space.
            if (planetMat != null)
            {
                float a = -turned * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
                planetMat.SetVector("_LightDir", new Vector4(lightDir.x * c - lightDir.y * s, lightDir.x * s + lightDir.y * c, lightDir.z, lightDir.w));
            }
            Twinkle(stars, twinkle, clock);
        }

        /// The light on the planet comes from this direction (on screen: x right, y up); the menu points it at the sun.
        public void LightFrom(Vector2 dir)
        {
            var d = dir.normalized * new Vector2(lightDir.x, lightDir.y).magnitude;
            lightDir = new Vector4(d.x, d.y, lightDir.z, lightDir.w);
        }

        /// Draws the planet's glow, drawing and haze around this order (so it can pass in front of or behind other things).
        public void SetOrder(int order)
        {
            glow.GetComponent<Renderer>().sortingOrder = order - 10;
            planet.GetComponent<Renderer>().sortingOrder = order;
            rim.GetComponent<Renderer>().sortingOrder = order + 10;
        }

        /// Scatters starCount twinkling stars on the far side of a sphere of starDistance round centre (in parent's space).
        public static void AddStars(Transform parent, Material flat, int starCount, Vector3 centre, float starDistance, int seed,
            List<Transform> stars, List<(float size, float phase, float speed)> twinkle)
        {
            var rng = new System.Random(seed);
            var holder = new GameObject("Stars").transform;
            holder.SetParent(parent, false);
            for (int i = 0; i < starCount; i++)
            {
                // A random direction on the far side (z > 0), so the stars are behind everything as the camera sees it.
                Vector3 d;
                do d = new Vector3((float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f, (float)rng.NextDouble() * 2f - 1f);
                while (d.sqrMagnitude > 1f || d.sqrMagnitude < 0.05f || d.normalized.z < 0.15f);
                d.Normalize();
                float bright = (float)rng.NextDouble();
                var col = Color.Lerp(new Color(0.75f, 0.85f, 1f), new Color(1f, 0.85f, 0.95f), (float)rng.NextDouble());
                col.a = 0.55f + 0.45f * bright;
                var s = MenuArt.Card("star", holder, flat, MenuArt.Dot, col, -900);
                s.localPosition = centre + d * starDistance;
                s.localRotation = Quaternion.LookRotation(d);
                float size = starDistance * 0.004f * (0.5f + 1.3f * bright * bright);
                s.localScale = Vector3.one * size;
                stars.Add(s);
                twinkle.Add((size, (float)rng.NextDouble() * 10f, 1.2f + (float)rng.NextDouble() * 2.5f));
            }
        }

        public static void Twinkle(List<Transform> stars, List<(float size, float phase, float speed)> twinkle, float clock)
        {
            for (int i = 0; i < stars.Count; i++)
            {
                var (size, phase, speed) = twinkle[i];
                float k = 0.65f + 0.35f * Mathf.Sin(clock * speed + phase);
                stars[i].localScale = Vector3.one * size * k;
            }
        }

        /// Shows or hides the whole view.
        public void Show(bool on) => gameObject.SetActive(on);
    }
}

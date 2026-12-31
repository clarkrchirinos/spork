using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.Gameplay
{
    /// The open ocean around the cell: no floor, just deep water with big blurred shapes drifting at several depths
    /// below (out-of-focus creatures and patches of light) over slow clouds of light and shade, and small specks floating by. Colours follow the zone.
    public class Decor : MonoBehaviour
    {
        public static Color Water => Zones.All[0].water;

        class Blob
        {
            public Transform t;
            public Renderer r;
            public bool dark;
            public float speed, turn, depth, phase;
            public Vector3 baseScale;
            /// Its full colour in this zone, and how much of it shows right now (it fades near the edge of the area).
            public Color color;
            public float shown = -1f;
            public MaterialPropertyBlock look;
        }

        readonly List<Blob> blobs = new List<Blob>();
        /// The clouds of light and shade far below, and the specks floating past.
        Transform deep, specks;
        /// How far down the deep water is drawn, and how high the middle of the cloud of specks is.
        const float DeepY = -30f, SpecksY = -3f;
        Renderer deepR, specksR;
        Transform follow;
        float area;

        public static void Atmosphere(Camera cam, int zone = 0)
        {
            var z = Zones.All[Mathf.Clamp(zone, 0, Zones.All.Length - 1)];
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.02f;
            // Sunlight ripples faintly over the backs of the cells.
            Sea.Sunlight(0.9f, 24f, 0.42f);
            RenderSettings.fogColor = z.water;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = z.sky;
            RenderSettings.ambientEquatorColor = z.equator;
            RenderSettings.ambientGroundColor = z.ground;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = z.water;
            }
        }

        /// Fills the water around <paramref name="center"/>. Shapes that drift too far wrap around to the other side.
        public void Build(Material blobMat, Material glow, Transform center, float size = 45f, int blobCount = 80, int moteCount = 150, int seed = 42)
        {
            follow = center;
            area = size;
            var rnd = new System.Random(seed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var origin = center != null ? center.position : Vector3.zero;

            float[] depths = { -3.5f, -8f, -14f };
            for (int i = 0; i < blobCount; i++)
            {
                bool dark = i % 4 != 0;
                // Most of the dark shapes are other cells and strands of weed, far out of focus; the rest are plain blurs.
                int ghost = !dark ? 0 : i % 4 == 1 ? 0 : i % 4 == 2 ? 1 : 2;
                float depth = depths[i % depths.Length] + R(-1.5f, 1.5f);
                var go = new GameObject(dark ? "shape" : "light");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = FoodSpawner.Quad;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = blobMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                float k = Mathf.InverseLerp(-3.5f, -14f, depth);
                var scale = dark
                    ? (ghost == 1 ? new Vector3(1f, R(0.75f, 1f), 1f) * R(3f, 7.5f) : ghost == 2 ? new Vector3(R(7f, 13f), R(4f, 7f), 1f) : new Vector3(R(7f, 16f), R(3f, 6f), 1f)) * Mathf.Lerp(0.9f, 1.8f, k)
                    : Vector3.one * R(8f, 20f) * Mathf.Lerp(0.8f, 1.5f, k);
                go.transform.position = origin + new Vector3(R(-area, area), depth, R(-area, area));
                go.transform.rotation = Quaternion.Euler(90f, R(0f, 360f), 0f);
                go.transform.localScale = scale;
                var b = new Blob
                {
                    t = go.transform, r = r, dark = dark, depth = depth, baseScale = scale, phase = R(0f, 50f),
                    speed = dark ? R(0.8f, 2.4f) : R(0.15f, 0.6f), turn = R(-8f, 8f),
                };
                var mpb = new MaterialPropertyBlock();
                mpb.SetFloat("_Phase", b.phase);
                mpb.SetFloat("_Ghost", ghost);
                mpb.SetFloat("_Softness", dark ? R(0.55f, 0.8f) : R(0.8f, 1f));
                r.SetPropertyBlock(mpb);
                b.look = mpb;
                blobs.Add(b);
            }

            var deepGo = new GameObject("deep water");
            deep = deepGo.transform;
            deep.SetParent(transform, false);
            deep.rotation = Quaternion.Euler(90f, 0f, 0f);
            deep.localScale = new Vector3(320f, 320f, 1f);
            deepGo.AddComponent<MeshFilter>().sharedMesh = FoodSpawner.Quad;
            deepR = deepGo.AddComponent<MeshRenderer>();
            deepR.sharedMaterial = Sea.Look("SeaDeep");
            deepR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            deepR.receiveShadows = false;
            specks = Sea.Specks(transform, "SeaMotes", moteCount, 48f, seed);
            specksR = specks.GetComponent<Renderer>();
            Follow(origin);
            ApplyZone(0);
        }

        public void ApplyZone(int zone)
        {
            var z = Zones.All[Mathf.Clamp(zone, 0, Zones.All.Length - 1)];
            foreach (var b in blobs)
            {
                float k = Mathf.InverseLerp(-3.5f, -14f, b.depth);
                var c = b.dark ? Color.Lerp(z.dark, z.water * 0.5f, k * 0.4f) : z.light;
                c.a = b.dark ? Mathf.Min(1f, z.dark.a * 1.35f) * Mathf.Lerp(1f, 0.8f, k) : z.light.a * 1.6f;
                b.color = c;
                b.shown = -1f;
                Fade(b, follow != null ? follow.position : Vector3.zero);
            }
            var look = new MaterialPropertyBlock();
            look.SetColor("_Water", z.water);
            look.SetColor("_Dark", new Color(z.dark.r, z.dark.g, z.dark.b, 1f));
            look.SetColor("_Light", new Color(z.light.r, z.light.g, z.light.b, 1f));
            deepR.SetPropertyBlock(look);
            look.Clear();
            look.SetColor("_BaseColor", new Color(z.mote.r, z.mote.g, z.mote.b, 0.75f));
            specksR.SetPropertyBlock(look);
        }

        /// A shape fades away over this last share of the way out to the edge of the area, so it is already gone when it
        /// jumps round to the other side, and it fades in from nothing there.
        public const float FadeBand = 0.3f;

        /// How much of a shape shows this far from the middle: 1 well inside, 0 at the edge.
        public static float Shown(Vector3 from, float area)
        {
            float out_ = Mathf.Max(Mathf.Abs(from.x), Mathf.Abs(from.z)) / area;
            return Mathf.SmoothStep(0f, 1f, (1f - out_) / FadeBand);
        }

        void Fade(Blob b, Vector3 centre)
        {
            float shown = Shown(b.t.position - centre, area);
            if (Mathf.Abs(shown - b.shown) < 0.004f && (shown > 0f) == (b.shown > 0f)) return;
            b.shown = shown;
            var c = b.color;
            c.a *= shown;
            b.look.SetColor("_BaseColor", c);
            b.r.SetPropertyBlock(b.look);
        }

        /// Every drifting shape's spot and how much of it shows (for the checks).
        public IEnumerable<(Vector3 at, float shown)> Shapes()
        {
            foreach (var b in blobs) yield return (b.t.position, b.shown);
        }

        void Follow(Vector3 c)
        {
            deep.position = new Vector3(c.x, DeepY, c.z);
            specks.position = new Vector3(c.x, SpecksY, c.z);
        }

        void LateUpdate() => Step(Time.deltaTime, Time.time);

        /// One frame of drifting, dt seconds long.
        public void Step(float dt, float t)
        {
            var c = follow != null ? follow.position : Vector3.zero;
            foreach (var b in blobs)
            {
                b.t.Rotate(0f, 0f, b.turn * dt, Space.Self);
                var dir = b.t.right;
                dir.y = 0f;
                var p = b.t.position + dir.normalized * b.speed * dt;
                // Wrap shapes around the centre so the water never runs out.
                if (p.x - c.x > area) p.x -= area * 2f;
                if (p.x - c.x < -area) p.x += area * 2f;
                if (p.z - c.z > area) p.z -= area * 2f;
                if (p.z - c.z < -area) p.z += area * 2f;
                p.y = b.depth;
                b.t.position = p;
                Fade(b, c);
                float breathe = 1f + Mathf.Sin(t * 0.4f + b.phase) * 0.06f;
                b.t.localScale = new Vector3(b.baseScale.x * breathe, b.baseScale.y / breathe, 1f);
            }
            Follow(c);
        }
    }
}

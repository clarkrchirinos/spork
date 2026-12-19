using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.Gameplay
{
    /// The open ocean around the cell: no floor, just deep water with big blurred shapes drifting at several depths
    /// below (out-of-focus creatures and patches of light) and small specks floating by. Colours follow the zone.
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
        }

        readonly List<Blob> blobs = new List<Blob>();
        readonly List<(Transform t, Renderer r, Vector3 offset, float phase)> motes = new List<(Transform, Renderer, Vector3, float)>();
        Transform follow;
        float area;

        public static void Atmosphere(Camera cam, int zone = 0)
        {
            var z = Zones.All[Mathf.Clamp(zone, 0, Zones.All.Length - 1)];
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.02f;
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
                bool dark = i % 3 != 0;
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
                    ? new Vector3(R(7f, 16f), R(3f, 6f), 1f) * Mathf.Lerp(0.9f, 1.8f, k)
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
                mpb.SetFloat("_Softness", dark ? R(0.55f, 0.8f) : R(0.8f, 1f));
                r.SetPropertyBlock(mpb);
                blobs.Add(b);
            }

            var moteMesh = MeshKit.Cached("mote", bld => MeshKit.Sphere(bld, Matrix4x4.identity, 5, 3));
            for (int i = 0; i < moteCount; i++)
            {
                var go = new GameObject("mote");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = moteMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = glow;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var offset = new Vector3(R(-45f, 45f), R(-7f, 2.5f), R(-45f, 45f));
                go.transform.position = origin + offset;
                go.transform.localScale = Vector3.one * R(0.04f, 0.12f);
                motes.Add((go.transform, r, offset, R(0f, 10f)));
            }
            ApplyZone(0);
        }

        public void ApplyZone(int zone)
        {
            var z = Zones.All[Mathf.Clamp(zone, 0, Zones.All.Length - 1)];
            foreach (var b in blobs)
            {
                var mpb = new MaterialPropertyBlock();
                b.r.GetPropertyBlock(mpb);
                float k = Mathf.InverseLerp(-3.5f, -14f, b.depth);
                var c = b.dark ? Color.Lerp(z.dark, z.water * 0.5f, k * 0.4f) : z.light;
                c.a = b.dark ? Mathf.Min(1f, z.dark.a * 1.35f) * Mathf.Lerp(1f, 0.8f, k) : z.light.a * 1.6f;
                mpb.SetColor("_BaseColor", c);
                b.r.SetPropertyBlock(mpb);
            }
            var rnd = new System.Random(zone * 13 + 5);
            foreach (var m in motes) CellAssets.Tint(m.r, z.mote * (0.5f + (float)rnd.NextDouble() * 0.4f));
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime, t = Time.time;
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
                float breathe = 1f + Mathf.Sin(t * 0.4f + b.phase) * 0.06f;
                b.t.localScale = new Vector3(b.baseScale.x * breathe, b.baseScale.y / breathe, 1f);
            }
            foreach (var (tr, _, offset, phase) in motes)
            {
                var drift = new Vector3(Mathf.Sin(t * 0.21f + phase) * 0.9f, Mathf.Sin(t * 0.33f + phase * 1.7f) * 0.5f, Mathf.Cos(t * 0.17f + phase) * 0.9f);
                var p = new Vector3(c.x + Mathf.Repeat(offset.x - c.x + 45f, 90f) - 45f, offset.y, c.z + Mathf.Repeat(offset.z - c.z + 45f, 90f) - 45f);
                tr.position = p + drift;
            }
        }
    }
}

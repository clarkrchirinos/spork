using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.SpaceStage
{
    /// A planet as seen from space: the ball itself, the air round it and its ring (see Globe.shader).
    public class Globe : MonoBehaviour
    {
        /// How far the air is seen past the edge (of the radius).
        const float Room = 0.42f;

        public PlanetPlan plan;
        Transform ball, sail;
        Material ground, sky;
        Vector3 light;
        readonly List<Material> stuff = new List<Material>();
        float turned;

        public static Globe Make(Transform parent, PlanetPlan p, Color sunlight)
        {
            var g = new GameObject(p.name).AddComponent<Globe>();
            g.transform.SetParent(parent, false);
            g.transform.localPosition = p.at;
            g.plan = p;
            var light = g.light = -p.at.normalized;
            var up = Quaternion.Euler(p.lean, 0f, p.lean * 0.6f);
            g.transform.localRotation = up;

            var m = g.ground = g.Own("Globe");
            if (p.home) m.SetTexture("_BaseMap", Sea.Look("HomePlanet").GetTexture("_BaseMap"));
            m.SetFloat("_Home", p.home ? 1f : 0f);
            m.SetFloat("_Form", (int)p.form);
            m.SetFloat("_Style", p.Style);
            m.SetColor("_Sunlight", sunlight);
            m.SetFloat("_Big", p.radius);
            m.SetVector("_Seed", p.home ? Vector3.zero : p.seed);
            m.SetVector("_Light", light);
            // (The mesh is only where the shader looks for the ball: a little bigger, for it has corners.)
            g.ball = g.Part("ball", Mesh, m, p.radius * 1.03f);

            g.Paint();
            if (p.ringTo > 0f)
            {
                var n = up * Vector3.up;
                m.SetVector("_RingFrom", new Vector4(n.x, n.y, n.z, p.ringFrom));
                m.SetFloat("_RingTo", p.ringTo);
                var r = g.Own("GlobeRing");
                r.SetColor("_A", p.ringOne);
                r.SetColor("_B", p.ringTwo);
                r.SetFloat("_Big", p.radius);
                r.SetFloat("_From", p.ringFrom);
                r.SetFloat("_To", p.ringTo);
                r.SetVector("_Light", light);
                g.Part("ring", RingMesh(p.ringFrom, p.ringTo), r, p.radius);
            }
            return g;
        }

        /// How much of the globe is under the felt, by how far the Smother has grown there.
        static readonly float[] Covered = { 0f, 0.22f, 0.36f, 0.52f, 0.72f, 1f };
        /// Everything that can change on it, as it is now.
        public void Paint()
        {
            var p = plan;
            foreach (var (name, c) in new[] { ("_A", p.low), ("_B", p.mid), ("_C", p.high), ("_Sea", p.sea), ("_Air", p.sky), ("_Glow", p.glow), ("_Cloud", p.cloud) }) ground.SetColor(name, c);
            ground.SetFloat("_Caps", p.caps);
            ground.SetFloat("_Felt", Covered[Mathf.Clamp(p.felt, 0, Smother.Sizes)]);
            ground.SetFloat("_Lights", p.home ? 1f : p.people >= 0 ? p.felt >= (int)Smother.Grown.Thicket ? 0f : 0.6f : p.houses > 0 ? 0.25f + 0.4f * p.houses / Worlds.Full : 0f);
            if (p.sky.a > 0.02f)
            {
                if (sky == null)
                {
                    sky = Own("GlobeAir");
                    sky.SetFloat("_Big", p.radius);
                    sky.SetFloat("_Room", Room);
                    sky.SetVector("_Light", light);
                    Part("air", Mesh, sky, p.radius * (1f + Room) * 1.03f);
                }
                sky.SetColor("_Air", p.sky);
            }
            if (p.sail <= 0f) { if (sail != null) sail.gameObject.SetActive(false); return; }
            // The mirror (or the sail) hangs beside it, toward the sun.
            bool shade = Waking.TooHot(p);
            if (sail == null) { sail = Part(shade ? "shade sail" : "sun mirror", Waking.Sail(shade), Sea.Look("Works"), 1f); sail.SetParent(transform.parent, false); }
            sail.gameObject.SetActive(true);
            var side = Vector3.Cross(light, Vector3.up).normalized;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p.sail * 1.4f));
            sail.localPosition = p.at + (light * 0.75f + Vector3.up * 0.9f - side * 0.55f).normalized * p.radius * Mathf.Lerp(1.15f, 1.75f, k);
            sail.localScale = Vector3.one * p.radius * Mathf.Lerp(0.05f, 0.3f, k);
            var face = shade ? light : (light + (p.at - sail.localPosition).normalized).normalized;
            sail.localRotation = Quaternion.FromToRotation(Vector3.up, face);
        }
        /// Where the mirror is now, seen from your ship.
        public Vector3 SailAt => sail != null ? sail.position : transform.position;

        Material Own(string look)
        {
            var m = new Material(Sea.Look(look)) { name = plan.name + " " + look, hideFlags = HideFlags.DontSave };
            stuff.Add(m);
            return m;
        }

        Transform Part(string name, Mesh mesh, Material m, float size)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            t.localScale = Vector3.one * size;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return t;
        }

        static Mesh Mesh => MeshKit.CachedMesh("globe", () =>
        {
            const int round = 40, rings = 24;
            var v = new List<Vector3>();
            var tris = new List<int>();
            for (int j = 0; j <= rings; j++)
                for (int i = 0; i <= round; i++)
                {
                    float a = j * Mathf.PI / rings, b = i * 2f * Mathf.PI / round;
                    v.Add(new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b)));
                }
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < round; i++) { int a = j * (round + 1) + i, b = a + round + 1; tris.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 }); }
            var m = new Mesh();
            m.SetVertices(v);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        });

        static Mesh RingMesh(float from, float to) => MeshKit.CachedMesh($"globe ring {from:0.00} {to:0.00}", () =>
        {
            const int round = 160;
            var v = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i <= round; i++)
            {
                float a = i * 2f * Mathf.PI / round;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d * from);
                v.Add(d * to);
                if (i < round) { int k = i * 2; tris.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 }); }
            }
            var m = new Mesh();
            m.SetVertices(v);
            m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        });

        public void Step(float dt)
        {
            turned = Mathf.Repeat(turned + 360f / plan.turns * dt, 360f);
            ball.localRotation = Quaternion.Euler(0f, turned, 0f);
        }
        /// Turned so that this side looks that way (degrees).
        public void TurnTo(float degrees) { turned = degrees; Step(0f); }

        void OnDestroy() { foreach (var m in stuff) if (m != null) CellAssets.Kill(m); }
    }
}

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
        Transform ball;
        readonly List<Material> stuff = new List<Material>();
        float turned;

        public static Globe Make(Transform parent, PlanetPlan p, Color sunlight)
        {
            var g = new GameObject(p.name).AddComponent<Globe>();
            g.transform.SetParent(parent, false);
            g.transform.localPosition = p.at;
            g.plan = p;
            var light = -p.at.normalized;
            var up = Quaternion.Euler(p.lean, 0f, p.lean * 0.6f);
            g.transform.localRotation = up;

            var m = g.Own("Globe");
            if (p.home) m.SetTexture("_BaseMap", Sea.Look("HomePlanet").GetTexture("_BaseMap"));
            m.SetFloat("_Home", p.home ? 1f : 0f);
            m.SetFloat("_Lights", p.home ? 1f : p.people >= 0 ? 0.6f : 0f);
            m.SetFloat("_Form", (int)p.form);
            m.SetFloat("_Style", p.Style);
            foreach (var (name, c) in new[] { ("_A", p.low), ("_B", p.mid), ("_C", p.high), ("_Sea", p.sea), ("_Air", p.sky), ("_Glow", p.glow), ("_Cloud", p.cloud), ("_Sunlight", sunlight) }) m.SetColor(name, c);
            m.SetFloat("_Caps", p.caps);
            m.SetFloat("_Big", p.radius);
            m.SetVector("_Seed", p.home ? Vector3.zero : p.seed);
            m.SetVector("_Light", light);
            // (The mesh is only where the shader looks for the ball: a little bigger, for it has corners.)
            g.ball = g.Part("ball", Mesh, m, p.radius * 1.03f);

            if (p.sky.a > 0.02f)
            {
                var a = g.Own("GlobeAir");
                a.SetColor("_Air", p.sky);
                a.SetFloat("_Big", p.radius);
                a.SetFloat("_Room", Room);
                a.SetVector("_Light", light);
                g.Part("air", Mesh, a, p.radius * (1f + Room) * 1.03f);
            }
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

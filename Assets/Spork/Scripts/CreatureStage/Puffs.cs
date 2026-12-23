using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.CreatureStage
{
    /// Little soft clouds that come and go: dust under feet, smoke, spray and sparks. All of them are one mesh, so however many
    /// there are it is one thing to draw.
    public class Puffs : MonoBehaviour
    {
        struct Puff
        {
            public Vector3 at, way;
            public float age, life, from, to, fall, shine, seed;
            public Color color;
        }

        /// At most this many at once; then the oldest make room.
        public const int Most = 240;
        readonly List<Puff> puffs = new List<Puff>();
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector4> cards = new List<Vector4>();
        readonly List<int> tris = new List<int>();
        // (Its own dice, so that the rest of the game rolls the same numbers with or without dust.)
        readonly System.Random dice = new System.Random(7);
        Mesh mesh;
        MeshRenderer drawn;
        Camera cam;

        public int Count => puffs.Count;
        public float R(float a, float b) => a + (float)dice.NextDouble() * (b - a);

        public void Init(Camera c)
        {
            cam = c;
            mesh = new Mesh { name = "puffs", hideFlags = HideFlags.DontSave };
            mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            drawn = gameObject.AddComponent<MeshRenderer>();
            drawn.sharedMaterial = Sea.Look("LandPuff");
            drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            drawn.receiveShadows = false;
            drawn.enabled = false;
        }

        /// One puff: where, which way it drifts, for how long, its size at the start and the end, its colour (alpha: how thick),
        /// how fast it falls, and how much it shines by itself.
        public void Add(Vector3 at, Vector3 way, float life, float from, float to, Color color, float fall = 0f, float shine = 0f)
        {
            if (puffs.Count >= Most) puffs.RemoveAt(0);
            puffs.Add(new Puff { at = at, way = way, life = life, from = from, to = to, color = color, fall = fall, shine = shine, seed = R(0f, 1f) });
        }

        /// A ring of them bursting outwards.
        public void Burst(Vector3 at, float radius, int count, float speed, float life, float size, Color color, float fall = 0f)
        {
            for (int i = 0; i < count; i++)
            {
                float a = (i + R(0f, 0.8f)) * 2f * Mathf.PI / count;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Add(at + d * radius + Vector3.up * size * 0.3f, d * speed * R(0.6f, 1.2f) + Vector3.up * speed * R(0.15f, 0.5f), life * R(0.7f, 1.2f), size * 0.5f, size * R(1f, 1.6f), color, fall);
            }
        }

        public void Clear() { puffs.Clear(); Draw(); }

        void OnDestroy() => CellAssets.Kill(mesh);

        public void Step(float dt)
        {
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var p = puffs[i];
                p.age += dt;
                if (p.age >= p.life) { puffs.RemoveAt(i); continue; }
                p.way.y -= p.fall * dt;
                p.way *= Mathf.Exp(-1.6f * dt * (p.fall > 0f ? 0.3f : 1f));
                p.at += p.way * dt;
                puffs[i] = p;
            }
            Draw();
        }

        void Draw()
        {
            if (drawn.enabled != puffs.Count > 0) drawn.enabled = puffs.Count > 0;
            if (puffs.Count == 0 || cam == null) return;
            verts.Clear(); colors.Clear(); cards.Clear(); tris.Clear();
            Vector3 right = cam.transform.right, up = cam.transform.up;
            foreach (var p in puffs)
            {
                float k = p.age / p.life, size = Mathf.Lerp(p.from, p.to, 1f - (1f - k) * (1f - k));
                var c = p.color.linear;
                c.a = p.color.a * Mathf.Clamp01(k * 8f) * (1f - k * k);
                int n = verts.Count;
                float turn = p.seed * 6.28f + p.age * (p.seed - 0.5f) * 0.8f;
                Vector3 x = (right * Mathf.Cos(turn) + up * Mathf.Sin(turn)) * size, y = (up * Mathf.Cos(turn) - right * Mathf.Sin(turn)) * size;
                for (int i = 0; i < 4; i++)
                {
                    float u = i == 0 || i == 3 ? -1f : 1f, v = i < 2 ? -1f : 1f;
                    verts.Add(p.at + x * u + y * v);
                    colors.Add(c);
                    cards.Add(new Vector4(u, v, p.seed, p.shine));
                }
                tris.Add(n); tris.Add(n + 2); tris.Add(n + 1);
                tris.Add(n); tris.Add(n + 3); tris.Add(n + 2);
            }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, cards);
            mesh.SetTriangles(tris, 0);
        }
    }
}

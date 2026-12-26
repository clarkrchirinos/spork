using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// What boats leave behind them on the water. All of it is one mesh, so however many boats there are it is one thing to draw.
    public class Wakes : MonoBehaviour
    {
        struct Spot { public Vector3 at, side; public float half, age, strong; }
        class Trail { public readonly List<Spot> spots = new List<Spot>(); public bool there; }

        /// Seconds it is seen, metres between two places of it, how fast it gets wider, and how high over the water it lies.
        const float Life = 5.5f, Step_ = 1.3f, Spread = 0.55f, Over = 0.1f;

        readonly Dictionary<Vehicle, Trail> trails = new Dictionary<Vehicle, Trail>();
        readonly List<Vehicle> over = new List<Vehicle>();
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> tris = new List<int>();
        Mesh mesh;
        MeshRenderer drawn;
        public int Count => trails.Count;

        public static Wakes Make(Transform parent)
        {
            var w = new GameObject("Wakes").AddComponent<Wakes>();
            w.transform.SetParent(parent, false);
            w.mesh = new Mesh { name = "wakes", hideFlags = HideFlags.DontSave };
            w.mesh.MarkDynamic();
            w.gameObject.AddComponent<MeshFilter>().sharedMesh = w.mesh;
            w.drawn = w.gameObject.AddComponent<MeshRenderer>();
            w.drawn.sharedMaterial = Sea.Look("Wake");
            w.drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            w.drawn.receiveShadows = false;
            return w;
        }

        void OnDestroy() => CellAssets.Kill(mesh);

        public void Step(float dt, List<Vehicle> boats)
        {
            foreach (var t in trails.Values) t.there = false;
            foreach (var v in boats)
            {
                if (!v.Boat) continue;
                if (!trails.TryGetValue(v, out var t)) { if (v.pace < 0.8f) continue; trails[v] = t = new Trail(); }
                t.there = true;
                float half = v.body.shape.len * 0.5f * VehicleBody.BoatSize;
                var now = new Spot { at = v.at - v.Ahead * half * 0.55f, side = Vector3.Cross(Vector3.up, v.Ahead), half = v.body.shape.Wide(0.3f) * VehicleBody.BoatSize * 0.95f, strong = Mathf.InverseLerp(0.8f, 9f, v.pace) };
                now.at.y = Over;
                // (The last one goes along with the boat until it is far enough from the one before.)
                int n = t.spots.Count;
                if (n > 1 && (t.spots[n - 2].at - now.at).sqrMagnitude < Step_ * Step_) t.spots[n - 1] = now; else t.spots.Add(now);
            }
            verts.Clear(); colors.Clear(); uvs.Clear(); tris.Clear();
            over.Clear();
            foreach (var (v, t) in trails)
            {
                for (int i = 0; i < t.spots.Count; i++) { var s = t.spots[i]; s.age += dt; t.spots[i] = s; }
                t.spots.RemoveAll(s => s.age > Life);
                if (t.spots.Count == 0 || !t.there && t.spots.Count < 2) { over.Add(v); continue; }
                Draw(t);
            }
            foreach (var v in over) trails.Remove(v);
            if (drawn.enabled != tris.Count > 0) drawn.enabled = tris.Count > 0;
            if (tris.Count == 0) return;
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
        }

        void Draw(Trail t)
        {
            for (int i = 0; i < t.spots.Count; i++)
            {
                var s = t.spots[i];
                float k = s.age / Life, wide = s.half + Spread * s.age * (0.4f + s.strong);
                var c = new Color(0.95f, 0.99f, 1f, 0.8f * s.strong * (1f - k) * Mathf.Min(1f, 0.35f + s.age * 2f));
                int n = verts.Count;
                foreach (float x in new[] { -1f, 0f, 1f }) { verts.Add(s.at + s.side * x * wide); colors.Add(c); uvs.Add(new Vector2(x, 1f - k)); }
                if (i == 0) continue;
                for (int q = 0; q < 2; q++) { int a = n - 3 + q; tris.Add(a); tris.Add(a + 3); tris.Add(a + 1); tris.Add(a + 1); tris.Add(a + 3); tris.Add(a + 4); }
            }
        }
    }
}

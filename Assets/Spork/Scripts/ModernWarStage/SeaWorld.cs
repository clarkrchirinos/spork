using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// All the islands in one sea, and the sea. Whatever this stage wants to know about the land it asks here.
    public class SeaWorld : MonoBehaviour
    {
        /// How far one can look and go from the middle, how wide the sheet of water is, and how deep it is far from any island.
        public const float Reach = 1250f, SheetWide = 16000f, Deep = 30f;

        public SeaPlan plan;
        readonly List<IslandCopy> all = new List<IslandCopy>();
        public IReadOnlyList<IslandCopy> islands => all;
        public IslandCopy Yours => all[0];
        Mesh sheet;

        /// (The island in use is yours again afterwards.)
        public static SeaWorld Make(SeaPlan plan, Material part, Material water, Material ground)
        {
            var w = new GameObject("Sea world").AddComponent<SeaWorld>();
            w.plan = plan;
            for (int i = 0; i < plan.maps.Length; i++) w.all.Add(IslandCopy.Make(w.transform, plan, i, part, water, ground));
            plan.Use(0);
            w.Tell();
            w.Water(water);
            return w;
        }

        /// The shaders' picture of all the land.
        void Tell()
        {
            var pictures = new List<(float[], Color[], Vector3)>();
            foreach (var i in all) pictures.Add((i.high, i.colour, i.at));
            LandLook.Bake(pictures, Island.BakeSide);
        }

        void Water(Material look)
        {
            float h = SheetWide * 0.5f;
            sheet = new Mesh { name = "sea", hideFlags = HideFlags.DontSave, vertices = new[] { new Vector3(-h, 0f, -h), new Vector3(-h, 0f, h), new Vector3(h, 0f, h), new Vector3(h, 0f, -h) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            sheet.RecalculateNormals();
            sheet.RecalculateBounds();
            var go = new GameObject("Sea");
            go.transform.SetParent(transform, false);
            go.transform.position = Vector3.up * Island.SeaY;
            go.AddComponent<MeshFilter>().sharedMesh = sheet;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = look;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------- What there is at a place ----------

        /// The island whose land or shallows are there; null out at sea.
        public IslandCopy At(float x, float z)
        {
            IslandCopy best = null;
            float least = float.MaxValue;
            foreach (var i in all)
            {
                float dx = x - i.at.x, dz = z - i.at.z, far = dx * dx + dz * dz;
                if (far < least) (least, best) = (far, i);
            }
            return best != null && Mathf.Abs(x - best.at.x) <= Island.Extent && Mathf.Abs(z - best.at.z) <= Island.Extent ? best : null;
        }

        public float Height(float x, float z) => At(x, z)?.Height(x, z) ?? -Deep;
        public float Water(float x, float z) => At(x, z)?.Water(x, z) ?? Island.SeaY;
        public float Depth(float x, float z) => At(x, z)?.Depth(x, z) ?? Deep;
        public bool Blocked(Vector3 p, float room) => At(p.x, p.z)?.Blocked(p, room) ?? false;
        /// The ground, or the water over it.
        public float Top(float x, float z) => At(x, z) is IslandCopy i ? Mathf.Max(i.Height(x, z), i.Water(x, z)) : Island.SeaY;
        public Vector3 On(Vector3 p) => new Vector3(p.x, Top(p.x, p.z), p.z);

        /// Where a ray (from the pointer) meets land or water.
        public bool Under(Ray ray, out Vector3 hit)
        {
            hit = Vector3.zero;
            if (ray.direction.y > -0.001f) return false;
            // (Nothing is higher than this.)
            float t = Mathf.Max(0f, (90f - ray.origin.y) / ray.direction.y), before = t;
            for (int i = 0; i < 400; i++)
            {
                var p = ray.GetPoint(t);
                float over = p.y - Top(p.x, p.z);
                if (over <= 0f)
                {
                    float a = before, b = t;
                    for (int k = 0; k < 12; k++)
                    {
                        float m = (a + b) * 0.5f;
                        var q = ray.GetPoint(m);
                        if (q.y <= Top(q.x, q.z)) b = m; else a = m;
                    }
                    hit = ray.GetPoint(b);
                    return true;
                }
                before = t;
                t += Mathf.Max(0.5f, over * 0.4f);
            }
            return false;
        }

        /// The island the view is over, or the nearest one.
        public IslandCopy Nearest(Vector3 p)
        {
            var best = all[0];
            foreach (var i in all) if ((i.at - p).sqrMagnitude < (best.at - p).sqrMagnitude) best = i;
            return best;
        }

        public void Show(Vector3 eye) { foreach (var i in all) i.Show(eye); }

        /// Takes it all away again, with everything it made.
        public void Clear()
        {
            foreach (var i in all) i.Clear();
            all.Clear();
            if (sheet != null) CellAssets.Kill(sheet);
        }

        void OnDestroy() => Clear();
    }
}

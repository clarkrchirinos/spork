using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using UnityEngine;

namespace Spork.TribeStage
{
    /// A creature seen from far off, drawn as one piece instead of its 20 to 40 parts: a few frozen poses (standing, and four
    /// of a walk), shown one after the other like a flick book. Everyone who looks the same shares the same poses.
    public class FarBody : MonoBehaviour
    {
        class Poses
        {
            public Mesh[] mesh;
            public Material[] materials;
        }

        const int WalkPoses = 4;
        static readonly Dictionary<string, Poses> made = new Dictionary<string, Poses>();

        CreatureBody body;
        Poses poses;
        MeshFilter filter;
        MeshRenderer view;
        bool danced;
        readonly List<Renderer> parts = new List<Renderer>();

        /// Is the whole creature with all its parts being drawn (or the one piece)?
        public bool Near { get; private set; } = true;

        /// How it stands, as one piece.
        public Mesh Standing => poses?.mesh[0];

        /// Call when the body has just been built (before anything else is hung on it).
        public void Init(CreatureBody b)
        {
            body = b;
            parts.AddRange(b.GetComponentsInChildren<Renderer>());
            string key = JsonUtility.ToJson(b.design);
            if (!made.TryGetValue(key, out poses) || poses.mesh[0] == null) made[key] = poses = Make(b);
            var go = new GameObject("far body");
            go.transform.SetParent(transform, false);
            filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = poses.mesh[0];
            view = go.AddComponent<MeshRenderer>();
            view.sharedMaterials = poses.materials;
            view.enabled = false;
        }

        public void Show(bool near)
        {
            if (near == Near) return;
            Near = near;
            foreach (var r in parts) if (r != null) r.enabled = near;
            view.enabled = !near;
        }

        /// The pose for how it is walking now.
        public void Pose()
        {
            float phase = body.Slithers ? body.Skin.beat : body.stride;
            int k = body.walk < 0.05f ? 0 : 1 + Mathf.FloorToInt(Mathf.Repeat(phase, 2f * Mathf.PI) / (2f * Mathf.PI) * WalkPoses) % WalkPoses;
            if (filter.sharedMesh != poses.mesh[k]) filter.sharedMesh = poses.mesh[k];
            // (It dances from afar too, only without its arms and legs.)
            bool dances = body.move == CreatureBody.Together;
            if (!dances && !danced) return;
            danced = dances;
            var (at, turn, scale) = dances ? body.DancePose() : (Vector3.up * body.Lift, Quaternion.identity, Vector3.one);
            filter.transform.localScale = scale;
            filter.transform.SetLocalPositionAndRotation(at - turn * (Vector3.up * body.Lift * scale.y), turn);
        }

        Poses Make(CreatureBody b)
        {
            var p = new Poses { mesh = new Mesh[WalkPoses + 1] };
            var ground = b.groundAt;
            float walk = b.walk, stride = b.stride, beat = b.Skin.beat, swim = b.Skin.swim;
            bool wiggle = b.Skin.wiggle;
            // On flat ground, wherever it is now.
            b.groundAt = null;
            for (int i = 0; i <= WalkPoses; i++)
            {
                b.walk = b.Skin.swim = i == 0 ? 0f : 1f;
                b.stride = b.Skin.beat = i == 0 ? 0f : (i - 0.5f) / WalkPoses * 2f * Mathf.PI;
                b.Skin.wiggle = b.Slithers;
                // (A moment with its eyes open.)
                b.Animate(1.5f);
                p.mesh[i] = Join(b, out p.materials);
                p.mesh[i].name = b.design.name + " from afar " + i;
            }
            b.groundAt = ground;
            b.walk = walk;
            b.stride = stride;
            b.Skin.beat = beat;
            b.Skin.swim = swim;
            b.Skin.wiggle = wiggle;
            b.Animate(0f);
            return p;
        }

        /// All its parts as they are now in one mesh, with a piece for each material (nearly always just the skin).
        Mesh Join(CreatureBody b, out Material[] materials)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var skin = new List<Vector4>();
            var rest = new List<Vector4>();
            var mats = new List<Material>();
            var tris = new List<List<int>>();
            var uv = new List<Vector4>();
            var toBody = b.transform.worldToLocalMatrix;
            foreach (var r in parts)
            {
                var m = r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
                if (m == null) continue;
                int k = mats.IndexOf(r.sharedMaterial), first = verts.Count, count = m.vertexCount;
                if (k < 0) { k = mats.Count; mats.Add(r.sharedMaterial); tris.Add(new List<int>()); }
                var to = toBody * r.transform.localToWorldMatrix;
                var turn = to.inverse.transpose;
                foreach (var v in m.vertices) verts.Add(to.MultiplyPoint3x4(v));
                foreach (var v in m.normals) normals.Add(turn.MultiplyVector(v).normalized);
                var c = m.colors;
                if (c.Length == count) colors.AddRange(c);
                else for (int i = 0; i < count; i++) colors.Add(Color.white);
                foreach (var (channel, list) in new[] { (0, skin), (1, rest) })
                {
                    m.GetUVs(channel, uv);
                    if (uv.Count == count) list.AddRange(uv);
                    else for (int i = 0; i < count; i++) list.Add(Vector4.zero);
                }
                // A mirrored part is inside out.
                bool flip = to.determinant < 0f;
                var t = m.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    tris[k].Add(first + t[i]);
                    tris[k].Add(first + t[flip ? i + 2 : i + 1]);
                    tris[k].Add(first + t[flip ? i + 1 : i + 2]);
                }
            }
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, skin);
            mesh.SetUVs(1, rest);
            mesh.subMeshCount = tris.Count;
            for (int i = 0; i < tris.Count; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateBounds();
            materials = mats.ToArray();
            return mesh;
        }
    }
}

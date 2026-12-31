using System.Collections.Generic;
using UnityEngine;

namespace Spork.Cell
{
    /// The look of the underwater stages: their shared materials (in Resources/Look, made by the scene builder), the
    /// rippling sunlight, floating specks and beams of light.
    public static class Sea
    {
        static readonly Dictionary<string, Material> loaded = new Dictionary<string, Material>();

        public static Material Look(string name)
        {
            if (loaded.TryGetValue(name, out var m) && m != null) return m;
            m = Resources.Load<Material>("Look/" + name);
            if (m == null) Debug.LogError("[Spork] The material Look/" + name + " is missing. Run Spork > Build Sea Look.");
            loaded[name] = m;
            return m;
        }

        /// Smooth, softly shining skin: the cell's parts, fish, corals.
        public static Material Skin => Look("SeaSkin");

        static readonly int Light = Shader.PropertyToID("_SporkSea");

        /// Sets the rippling sunlight: how strong it is (0 = none), how high the water's surface is, and how fine the ripples are.
        public static void Sunlight(float strength, float waterY, float fineness) => Shader.SetGlobalVector(Light, new Vector4(strength, waterY, fineness, 0f));

        /// Specks or bubbles floating round the camera (see SeaDust): one mesh, whatever their number. reach is how far
        /// from its own middle it can be seen; move it along with the camera.
        public static Transform Specks(Transform parent, string look, int count, float reach, int seed = 3)
        {
            var mesh = MeshKit.CachedMesh("seaSpecks" + look + count + "_" + reach, () =>
            {
                var rnd = new System.Random(seed);
                float R() => (float)rnd.NextDouble();
                var v = new List<Vector3>();
                var at = new List<Vector4>();
                var tris = new List<int>();
                for (int i = 0; i < count; i++)
                {
                    int k = v.Count;
                    var p = new Vector4(R(), R(), R(), R());
                    v.Add(new Vector3(-0.5f, -0.5f)); v.Add(new Vector3(0.5f, -0.5f)); v.Add(new Vector3(0.5f, 0.5f)); v.Add(new Vector3(-0.5f, 0.5f));
                    for (int j = 0; j < 4; j++) at.Add(p);
                    tris.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                }
                return Finish(v, null, at, tris, reach);
            });
            return Floating(parent, look, mesh);
        }

        /// Beams of sunlight round the camera (see SeaRays).
        public static Transform Beams(Transform parent, string look, int count, float reach, int seed = 9)
        {
            var mesh = MeshKit.CachedMesh("seaBeams" + look + count + "_" + reach, () =>
            {
                var rnd = new System.Random(seed);
                float R() => (float)rnd.NextDouble();
                var v = new List<Vector3>();
                var uv = new List<Vector2>();
                var at = new List<Vector4>();
                var tris = new List<int>();
                for (int i = 0; i < count; i++)
                {
                    int k = v.Count;
                    var p = new Vector4(R(), R(), Mathf.Lerp(0.5f, 2.6f, R() * R()), R());
                    foreach (var c in new[] { new Vector2(-1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-1f, 1f) }) { v.Add(c); uv.Add(c); at.Add(p); }
                    tris.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                }
                return Finish(v, uv, at, tris, reach);
            });
            return Floating(parent, look, mesh);
        }

        static Mesh Finish(List<Vector3> v, List<Vector2> uv, List<Vector4> at, List<int> tris, float reach)
        {
            var m = new Mesh();
            m.SetVertices(v);
            if (uv != null) m.SetUVs(0, uv);
            m.SetUVs(1, at);
            m.SetTriangles(tris, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one * reach * 2f);
            return m;
        }

        static Transform Floating(Transform parent, string look, Mesh mesh)
        {
            var go = new GameObject(look);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Look(look);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }
    }
}

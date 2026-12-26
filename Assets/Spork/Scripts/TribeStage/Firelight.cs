using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// Fire: the flames, the light they give, and a burning branch. For the campfire, the tree the lightning hits and the
    /// branch that is carried home.
    public class Firelight
    {
        public static readonly Color Colour = new Color(1f, 0.55f, 0.22f);
        public const float Reach = 30f;
        readonly Light lamp;

        public Firelight(Transform parent)
        {
            lamp = new GameObject("firelight").AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.transform.SetParent(parent, false);
            lamp.range = Reach;
            lamp.color = Colour;
            lamp.shadows = LightShadows.None;
        }

        /// The light is at this place now: this bright by day or by night (0..1), and this much of it (1 is a campfire).
        public void Set(Vector3 at, float night, float much, float clock)
        {
            float k = much * (1f + 0.09f * Mathf.Sin(clock * 9.1f) + 0.07f * Mathf.Sin(clock * 14.7f + 1f));
            lamp.transform.position = at;
            lamp.intensity = Mathf.Lerp(2f, 26f, night) * k;
            Shader.SetGlobalVector("_SporkFireAt", new Vector4(at.x, at.y, at.z, Reach));
            Shader.SetGlobalColor("_SporkFireColor", Colour.linear * (Mathf.Lerp(0.15f, 2.2f, night) * k));
        }

        /// Some other light in the place of the fire's, without a lamp of its own.
        public static void Shine(Vector3 at, float reach, Color light)
        {
            Shader.SetGlobalVector("_SporkFireAt", new Vector4(at.x, at.y, at.z, reach));
            Shader.SetGlobalColor("_SporkFireColor", light);
        }

        public static void Dark()
        {
            Shader.SetGlobalColor("_SporkFireColor", Color.clear);
            Shader.SetGlobalInteger(LampCountId, 0);
        }

        /// The most small lights a village has at once, and the most there is room for (a city seen from above).
        public const int MostLamps = 12, Room = 32;
        static readonly Vector4[] lamps = new Vector4[Room];
        static readonly int LampsId = Shader.PropertyToID("_SporkLamps"), LampCountId = Shader.PropertyToID("_SporkLampCount"), LampColorId = Shader.PropertyToID("_SporkLampColor");

        /// The small lights of the night (where, and how far each reaches): the first few of them light everything near them.
        public static void Lamps(List<Vector4> all, float night, int most = MostLamps, float strong = 1f)
        {
            int n = night > 0.02f ? Mathf.Min(all.Count, Mathf.Min(most, Room)) : 0;
            for (int i = 0; i < n; i++) lamps[i] = all[i];
            Shader.SetGlobalInteger(LampCountId, n);
            if (n == 0) return;
            Shader.SetGlobalVectorArray(LampsId, lamps);
            Shader.SetGlobalColor(LampColorId, Colour.linear * (1.5f * night * strong));
        }

        /// Flames as big as a campfire's (scale them for others).
        public static Transform Flames(Transform parent)
        {
            var root = new GameObject("flames").transform;
            root.SetParent(parent, false);
            var go = new GameObject("fire");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = MeshKit.CachedMesh("fireCards", Cards);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Sea.Look("LandFire");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return root;
        }

        /// Flat cards that the shader turns to the camera: the glow behind, a big flame between smaller ones, and sparks.
        static Mesh Cards()
        {
            var at = new List<Vector3>();
            var uv = new List<Vector4>();
            var size = new List<Vector2>();
            var tris = new List<int>();
            void Card(Vector3 foot, int kind, float half, float tall, float seed)
            {
                int n = at.Count;
                foreach (var (x, y) in new[] { (-1f, 0f), (-1f, 1f), (1f, 1f), (1f, 0f) })
                {
                    at.Add(foot);
                    uv.Add(new Vector4(x, y, kind, seed));
                    size.Add(new Vector2(half, tall));
                }
                tris.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
            }
            Card(new Vector3(0f, -1.3f, 0f), 1, 2.3f, 4.4f, 1f);
            Card(new Vector3(-0.42f, 0.06f, 0.22f), 0, 0.62f, 1.45f, 3f);
            Card(new Vector3(0.46f, 0.06f, 0.1f), 0, 0.58f, 1.3f, 7f);
            Card(new Vector3(0f, 0.08f, 0f), 0, 0.98f, 2.25f, 5f);
            Card(new Vector3(0.1f, 0.04f, -0.36f), 0, 0.5f, 0.95f, 11f);
            Card(new Vector3(0f, 0.3f, 0f), 2, 1f, 3.6f, 13f);
            var m = new Mesh();
            m.SetVertices(at);
            m.SetUVs(0, uv);
            m.SetUVs(1, size);
            m.SetTriangles(tris, 0);
            m.bounds = new Bounds(new Vector3(0f, 1.2f, 0f), new Vector3(5f, 6f, 5f));
            return m;
        }

        /// They flicker, and are this big (0: no flames).
        public static void Flicker(Transform flames, float clock, float size)
        {
            if (flames.gameObject.activeSelf != size > 0.01f) flames.gameObject.SetActive(size > 0.01f);
            flames.localScale = Vector3.one * size;
            // (The flames themselves move in the shader; this is the fire breathing.)
            foreach (Transform t in flames) t.localScale = new Vector3(1f, 1f + 0.05f * Mathf.Sin(clock * 5f) + 0.04f * Mathf.Sin(clock * 8.3f), 1f);
        }

        /// A branch with one burning end. It lies along its z.
        public static Transform Branch(Transform parent, out Transform flames)
        {
            var root = new GameObject("burning branch").transform;
            root.SetParent(parent, false);
            Village.Piece(root, "wood", MeshKit.Cached("burningBranch", b =>
            {
                MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0f, -0.6f), Vector3.zero, Vector3.one), 6, 0.06f, 1.35f, 0.045f);
                MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0f, 0.1f), new Vector3(-20f, 40f, 0f), Vector3.one), 5, 0.035f, 0.4f, 0.015f);
                MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0f, 0.35f), new Vector3(15f, -45f, 0f), Vector3.one), 5, 0.03f, 0.32f, 0.015f);
            }), CellAssets.part, Island.Bark);
            flames = Flames(root);
            flames.localPosition = new Vector3(0f, -0.06f, 0.68f);
            return root;
        }

        /// The branch is held across a creature's mouth, burning end up and clear of its face.
        public static void Hold(Transform branch, Transform flames, Spork.Creature.CreatureBody body, float size, float clock)
        {
            var side = body.transform.right;
            branch.localScale = Vector3.one * size;
            branch.SetPositionAndRotation(body.MouthPoint + body.transform.forward * (0.06f * size), Quaternion.LookRotation(side + Vector3.up * 0.25f, Vector3.up));
            Burn(branch, flames, clock);
        }

        /// Flames go up, however the branch lies.
        public static void Burn(Transform branch, Transform flames, float clock)
        {
            Flicker(flames, clock, 0.4f);
            flames.rotation = Quaternion.identity;
        }
    }
}

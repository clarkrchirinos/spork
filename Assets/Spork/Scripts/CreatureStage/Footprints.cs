using Spork.Cell;
using Spork.Creature;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.CreatureStage
{
    /// Ground impressions in one bounded mesh. No objects, colliders or textures per step.
    public sealed class Footprints : MonoBehaviour
    {
        public const int Capacity = 128;
        const float Life = 7f;
        readonly Vector3[] vertices = new Vector3[Capacity * 4];
        readonly Vector4[] stamps = new Vector4[Capacity * 4];
        Mesh mesh;
        Material ink;
        MeshRenderer surface;
        Camera eye;
        LandLook land;
        int cursor;
        bool changed, right;
        float expires;

        public void Init(LandLook look, Camera camera)
        {
            (land, eye) = (look, camera);
            mesh = new Mesh { name = "Footprints" };
            mesh.MarkDynamic();
            var triangles = new int[Capacity * 6];
            for (int i = 0, v = 0; i < triangles.Length; i += 6, v += 4)
            {
                triangles[i] = v;
                triangles[i + 1] = triangles[i + 4] = v + 2;
                triangles[i + 2] = triangles[i + 3] = v + 1;
                triangles[i + 5] = v + 3;
            }
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            ink = new Material(Resources.Load<Shader>("Look/Footprints"));
            surface = gameObject.AddComponent<MeshRenderer>();
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.receiveShadows = false;
            surface.sharedMaterial = ink;
            surface.enabled = false;
        }

        void OnEnable() => CreatureBody.FootDown += Touch;
        void OnDisable() => CreatureBody.FootDown -= Touch;

        void OnDestroy()
        {
            CellAssets.Kill(mesh);
            CellAssets.Kill(ink);
        }

        void Touch(CreatureBody body, Vector3 foot)
        {
            if (eye == null || (foot - eye.transform.position).sqrMagnitude > 35f * 35f) return;
            Stamp(foot, body.transform.forward, Mathf.Abs(body.transform.lossyScale.x) * body.PartSize);
        }

        public void FirstPerson(Vector3 at, Vector3 travel)
        {
            travel.y = 0f;
            travel.Normalize();
            right = !right;
            Stamp(at + Vector3.Cross(Vector3.up, travel) * (right ? 0.15f : -0.15f), travel, 1.1f);
        }

        void Stamp(Vector3 foot, Vector3 direction, float size)
        {
            if (land == null || land.ground == null) return;
            float y = land.ground(foot.x, foot.z);
            // Skip water, raised decks, and actors posed on a different floor.
            if (y < Island.WaterY(foot.x, foot.z) || Mathf.Abs(foot.y - y) > 0.09f) return;
            direction.y = 0f;
            direction.Normalize();
            if (direction.sqrMagnitude < 0.5f) return;
            size = Mathf.Clamp(size, 0.48f, 2.8f);
            var forward = direction * (0.178f * size);
            var side = Vector3.Cross(Vector3.up, direction) * (0.135f * size);
            int first = cursor * 4;
            for (int i = 0; i < 4; i++)
            {
                float x = (i & 1) * 2 - 1, z = (i & 2) - 1;
                var p = foot + side * x + forward * (z + 0.25f);
                p.y = land.ground(p.x, p.z) + 0.014f;
                vertices[first + i] = transform.InverseTransformPoint(p);
                stamps[first + i] = new Vector4(x, z, Time.time, 1f / Life);
            }
            cursor = (cursor + 1) % Capacity;
            expires = Time.time + Life;
            changed = true;
        }

        void LateUpdate()
        {
            if (surface == null) return;
            if (changed)
            {
                mesh.vertices = vertices;
                mesh.SetUVs(0, stamps);
                mesh.RecalculateBounds();
                surface.enabled = true;
                changed = false;
            }
            else if (surface.enabled && Time.time >= expires) surface.enabled = false;
        }
    }
}

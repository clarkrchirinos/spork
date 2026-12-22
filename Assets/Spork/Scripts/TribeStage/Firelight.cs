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

        public static void Dark() => Shader.SetGlobalColor("_SporkFireColor", Color.clear);

        /// Flames as big as a campfire's (scale them for others).
        public static Transform Flames(Transform parent)
        {
            var root = new GameObject("flames").transform;
            root.SetParent(parent, false);
            void Flame(string name, float wide, float tall, Color c) => Village.Piece(root, name, MeshKit.Cached(name, b =>
            {
                for (int i = 0; i < 4; i++)
                    MeshKit.Cone(b, MeshKit.TRS(new Vector3(Mathf.Cos(i * 1.7f), 0f, Mathf.Sin(i * 1.7f)) * wide * 0.45f + Vector3.up * 0.25f, new Vector3(-90f + i * 5f, i * 40f, 0f), Vector3.one), 6, wide * 0.55f, tall * (1f - i * 0.14f));
            }), CellAssets.glow, c);
            Flame("fireOuter", 0.7f, 1.5f, new Color(1.5f, 0.55f, 0.12f));
            Flame("fireInner", 0.42f, 1.75f, new Color(1.9f, 1.3f, 0.4f));
            return root;
        }

        /// They flicker, and are this big (0: no flames).
        public static void Flicker(Transform flames, float clock, float size)
        {
            if (flames.gameObject.activeSelf != size > 0.01f) flames.gameObject.SetActive(size > 0.01f);
            flames.localScale = Vector3.one * size;
            foreach (Transform t in flames) t.localScale = new Vector3(1f, 1f + 0.16f * Mathf.Sin(clock * (t.name == "fireOuter" ? 8f : 11f)), 1f);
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

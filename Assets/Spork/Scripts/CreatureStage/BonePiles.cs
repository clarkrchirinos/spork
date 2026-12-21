using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.CreatureStage
{
    /// Piles of old bones around the island. Standing at one and holding E for 2 seconds digs through it: it gives a part
    /// not found yet (or some DNA, once every part is found). Each pile can be dug once.
    public class BonePiles : MonoBehaviour
    {
        public class Pile
        {
            public Vector3 at;
            public Transform model;
            public bool dug;
        }

        public readonly List<Pile> piles = new List<Pile>();
        /// The pile being dug now, and how far through it is (0..1).
        public Pile digging;
        public float progress;

        public const int Count = 12;
        public const float DigTime = 2f, Reach = 1.6f, Gap = 30f, FromNests = 12f, FromHome = 30f;
        /// DNA for a pile once every part has been found.
        public const int DnaInstead = 25;
        public static readonly Color Bone = new Color(0.93f, 0.9f, 0.8f), OldBone = new Color(0.6f, 0.58f, 0.54f);

        Island island;

        public void Init(Island i, Wildlife wild, int seed = 61)
        {
            island = i;
            for (int c = transform.childCount - 1; c >= 0; c--) CellAssets.Kill(transform.GetChild(c).gameObject);
            piles.Clear();
            digging = null;
            progress = 0f;
            var rnd = new System.Random(seed);
            for (int tries = 0; piles.Count < Count && tries < 4000; tries++)
            {
                // A few in each area, round the whole island.
                var area = (Area)(piles.Count % 3);
                float x = ((float)rnd.NextDouble() * 2f - 1f) * Island.CoastRadius, z = ((float)rnd.NextDouble() * 2f - 1f) * Island.CoastRadius;
                if (Island.Out(x, z) > 0.85f || Island.AreaAt(x, z) != area) continue;
                float y = Island.Height(x, z);
                if (y < Island.WaterY(x, z) + 1.2f || Island.Normal(x, z).y < 0.85f) continue;
                var p = new Vector3(x, y, z);
                if ((new Vector2(x, z) - Island.NestSpot).magnitude < FromHome) continue;
                if (island.InObstacle(p, 2.5f, out _)) continue;
                bool near = false;
                foreach (var o in piles) if ((o.at - p).magnitude < Gap) { near = true; break; }
                if (wild != null) foreach (var n in wild.nests) if ((n.at - p).magnitude < FromNests) { near = true; break; }
                if (near) continue;
                piles.Add(new Pile { at = p, model = Model(p, piles.Count) });
            }
        }

        static Transform Piece(Transform parent, Mesh mesh, Vector3 pos, Vector3 euler, Vector3 scale, Color c)
        {
            var go = new GameObject("bone");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = CellAssets.part;
            CellAssets.Tint(r, c);
            return go.transform;
        }

        /// A heap of bones: a few long bones with knobbly ends, some curved ribs, and a skull with dark eye holes.
        Transform Model(Vector3 at, int seed)
        {
            var root = new GameObject("bone pile " + seed).transform;
            root.SetParent(transform, false);
            root.position = at;
            root.rotation = Quaternion.Euler(0f, seed * 67f % 360f, 0f);
            var longBone = MeshKit.Cached("longBone", b =>
            {
                MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0f, -0.5f), Vector3.zero, Vector3.one), 6, 0.06f, 1f, 0.06f);
                foreach (float z in new[] { -0.5f, 0.5f })
                {
                    MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0.05f, 0f, z), Vector3.zero, Vector3.one * 0.11f), 6, 4);
                    MeshKit.Sphere(b, MeshKit.TRS(new Vector3(-0.05f, 0f, z), Vector3.zero, Vector3.one * 0.11f), 6, 4);
                }
            });
            var rib = MeshKit.Cached("rib", b =>
            {
                for (int i = 0; i < 6; i++)
                {
                    float a0 = i / 6f * Mathf.PI, a1 = (i + 1) / 6f * Mathf.PI;
                    var p0 = new Vector3(Mathf.Cos(a0) * 0.5f, Mathf.Sin(a0) * 0.5f, 0f);
                    var p1 = new Vector3(Mathf.Cos(a1) * 0.5f, Mathf.Sin(a1) * 0.5f, 0f);
                    MeshKit.Cone(b, Matrix4x4.TRS(p0, Quaternion.LookRotation(p1 - p0), Vector3.one), 5, 0.035f, (p1 - p0).magnitude * 1.05f, 0.035f);
                }
            });
            var skull = MeshKit.Cached("skull", b =>
            {
                MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.22f, 0f), Vector3.zero, new Vector3(0.3f, 0.26f, 0.34f)), 9, 6);
                MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.14f, 0.26f), Vector3.zero, new Vector3(0.2f, 0.14f, 0.2f)), 8, 5);
            });
            var hole = MeshKit.Cached("skullEye", b => MeshKit.Sphere(b, Matrix4x4.identity, 6, 4));
            var r = new System.Random(seed + 5);
            float F() => (float)r.NextDouble();
            for (int i = 0; i < 4; i++)
                Piece(root, longBone, new Vector3(F() * 1.2f - 0.6f, 0.08f + i * 0.05f, F() * 1.2f - 0.6f), new Vector3(0f, F() * 180f, F() * 10f), Vector3.one * (0.9f + F() * 0.5f), Bone);
            for (int i = 0; i < 4; i++)
                Piece(root, rib, new Vector3(-0.2f + i * 0.16f, 0f, 0.4f), new Vector3(-80f + F() * 20f, 90f, 0f), Vector3.one * (0.8f - i * 0.08f), Color.Lerp(Bone, OldBone, 0.15f));
            var s = Piece(root, skull, new Vector3(0.5f, 0f, -0.35f), new Vector3(0f, 200f, 0f), Vector3.one * 1.1f, Bone);
            foreach (float x in new[] { -0.1f, 0.1f })
                Piece(s, hole, new Vector3(x, 0.27f, 0.25f), Vector3.zero, Vector3.one * 0.08f, new Color(0.15f, 0.12f, 0.12f));
            return root;
        }

        /// The undug pile within reach of a creature at `at` (or null).
        public Pile InReach(Vector3 at, float radius)
        {
            foreach (var p in piles)
                if (!p.dug && new Vector2(p.at.x - at.x, p.at.z - at.z).magnitude < Reach + radius) return p;
            return null;
        }

        /// Digs for one step while E is held next to a pile. Returns the pile when the dig finishes (null otherwise).
        public Pile Dig(Vector3 at, float radius, bool held, float dt)
        {
            var p = held ? InReach(at, radius) : null;
            if (p == null || p != digging) { digging = p; progress = 0f; }
            if (p == null) return null;
            progress += dt / DigTime;
            if (progress < 1f) return null;
            digging = null;
            progress = 0f;
            MarkDug(p);
            return p;
        }

        /// Dug through: the bones are scattered flat and old, and can't be dug again.
        public void MarkDug(Pile p)
        {
            p.dug = true;
            p.model.localScale = new Vector3(1.2f, 0.4f, 1.2f);
            foreach (var r in p.model.GetComponentsInChildren<Renderer>()) CellAssets.Tint(r, OldBone);
        }

        public int Dug => piles.FindAll(p => p.dug).Count;
    }
}

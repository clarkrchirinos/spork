using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.CreatureStage
{
    /// Leaves on the trees near you, one by one. The same few hundred bunches go along with you: always on the nearest trees. Far
    /// off they shrink away, and only the round shape under them is left.
    public class Leaves : MonoBehaviour
    {
        /// So many bunches at most, and as far as this.
        public const int Most = 420;
        public const float Reach = 80f;
        /// After you have gone so far, others are the nearest.
        const float Again = 3f;

        /// The bunches it goes by (those of the island, or of the one the view is over).
        List<Island.Crown> crowns;
        readonly List<MeshRenderer> pool = new List<MeshRenderer>();
        readonly List<MeshFilter> shapes = new List<MeshFilter>();
        readonly List<(float far, int who)> near = new List<(float, int)>();
        Vector3 from = Vector3.one * 1e6f;
        MaterialPropertyBlock block;
        static readonly int LeafId = Shader.PropertyToID("_Leaf"), ReachId = Shader.PropertyToID("_SporkLeafReach");

        /// How many bunches have leaves now.
        public int Count { get; private set; }

        public static Leaves On(Island island)
        {
            var l = new GameObject("Leaves").AddComponent<Leaves>();
            l.transform.SetParent(island.transform, false);
            l.crowns = island.crowns;
            l.block = new MaterialPropertyBlock();
            return l;
        }

        /// From now on it goes by these bunches.
        public void Of(List<Island.Crown> others) { crowns = others; from = Vector3.one * 1e6f; }

        public void Step(Vector3 eye)
        {
            if ((eye - from).sqrMagnitude < Again * Again) return;
            from = eye;
            near.Clear();
            for (int i = 0; i < crowns.Count; i++)
            {
                float far = (crowns[i].at - eye).sqrMagnitude;
                if (far < (Reach + 6f) * (Reach + 6f)) near.Add((far, i));
            }
            near.Sort((a, b) => a.far.CompareTo(b.far));
            Count = Mathf.Min(near.Count, Most);
            // (They are gone before the last bunch that can have any, so nothing pops up.)
            Shader.SetGlobalFloat(ReachId, near.Count > Most ? Mathf.Min(Reach, Mathf.Sqrt(near[Most - 1].far) - Again - 3f) : Reach);
            while (pool.Count < Count)
            {
                var go = new GameObject("leaves");
                go.transform.SetParent(transform, false);
                shapes.Add(go.AddComponent<MeshFilter>());
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = Sea.Look("LandLeaves");
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pool.Add(r);
            }
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i].enabled != i < Count) pool[i].enabled = i < Count;
                if (i >= Count) continue;
                var c = crowns[near[i].who];
                pool[i].transform.SetPositionAndRotation(c.at, c.turn);
                pool[i].transform.localScale = c.size;
                shapes[i].sharedMesh = Island.LeafShell(c.which);
                block.SetColor(LeafId, c.color);
                pool[i].SetPropertyBlock(block);
            }
        }
    }
}

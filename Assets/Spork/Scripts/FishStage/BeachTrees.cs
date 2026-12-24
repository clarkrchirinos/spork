using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;
using Ink = Spork.Creature.Sculpt.Ink;

namespace Spork.FishStage
{
    /// The leafy trees above the beach and on the hills round the bay: the first that a fish sees of the land it is heading for,
    /// so they are the trees that grow on the plains there. Joined into a few meshes.
    public static class BeachTrees
    {
        public const int Beach = 26, Hills = 34, Shapes = 4;
        /// The bare sand and the way up the beach stay open (m from the middle), and trees keep apart.
        public const float Way = 13f, Apart = 6.5f;

        /// Where they stand, and the meshes they are joined into.
        public class Wood
        {
            public readonly List<Vector3> at = new List<Vector3>();
            public readonly Dictionary<int, Joined> parts = new Dictionary<int, Joined>();
        }

        /// Puts them up. Gives where they stand (for the checks).
        public static List<Vector3> Plant(Transform parent, Wood wood)
        {
            foreach (var p in wood.parts)
            {
                var go = new GameObject("trees " + p.Key);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = p.Value.Make();
                go.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("SeaPlant");
            }
            return wood.at;
        }

        /// Works out where they stand, and their shapes. (Can be done on any core.)
        public static Wood Grow()
        {
            var rnd = new System.Random(91);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var wood = new Wood();
            var (at, parts) = (wood.at, wood.parts);
            var shapes = new Shape[Shapes];
            System.Threading.Tasks.Parallel.For(0, Shapes, BayShapes.Cores, k => { var s = new Sculpt(); Tree(s, k, Leaves[k], Bark); shapes[k] = s.Shape("beach tree").Smooth().Shrink(); });
            void Try(float x, float z)
            {
                float y = Bay.SeabedY(x, z);
                if (y < Bay.GrassLevel(x, z) + 0.6f || Bay.SeabedNormal(x, z).y < 0.72f) return;
                var p = new Vector3(x, y - 0.1f, z);
                if (at.Exists(o => (o - p).sqrMagnitude < Apart * Apart)) return;
                at.Add(p);
                int side = x < -40f ? 0 : x > 40f ? 1 : 2;
                if (!parts.TryGetValue(side, out var list)) parts[side] = list = new Joined("beach trees", true);
                list.Add(shapes[rnd.Next(Shapes)], Matrix4x4.TRS(p, Quaternion.Euler(0f, R(0f, 360f), 0f), Vector3.one * R(0.85f, 1.45f)));
            }
            for (int tries = 0; at.Count < Beach && tries < 900; tries++)
            {
                float x = R(-Bay.HalfWidth - 10f, Bay.HalfWidth + 10f);
                if (Mathf.Abs(x) > Way) Try(x, Bay.ShoreZ + R(20f, Bay.BeachEnd - 4f));
            }
            for (int tries = 0; at.Count < Beach + Hills && tries < 1500; tries++) Try((rnd.Next(2) == 0 ? -1f : 1f) * R(Bay.HalfWidth - 4f, Bay.HalfWidth + 20f), R(Bay.DeepZ, Bay.ShoreZ + 30f));
            System.Threading.Tasks.Parallel.ForEach(parts.Values, BayShapes.Cores, p => p.Work());
            return wood;
        }

        static readonly Color[] Leaves = { new Color(0.93f, 0.5f, 0.72f), new Color(0.72f, 0.32f, 0.8f), new Color(0.97f, 0.62f, 0.78f), new Color(0.6f, 0.26f, 0.72f) };
        static readonly Color Bark = new Color(0.4f, 0.27f, 0.21f);

        /// A leafy tree in any colours, about 5 m high, with its light painted on (COLOR as Spork/SeaPlant and Spork/Meadow want it:
        /// a is how much a spot moves in the wind).
        public static Mesh Tree(string name, int which, Color leaf, Color bark) => Sculpt.Cached(name, s => Tree(s, which, leaf, bark));

        static void Tree(Sculpt s, int which, Color leaf, Color bark)
        {
            var rnd = new System.Random(which * 9 + 4);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            Ink Own(Color c, float sway) { var l = c.linear; return new Ink { paint = new Color(l.r, l.g, l.b, sway) }; }
            float high = R(2.8f, 3.6f), bend = R(0.15f, 0.4f), turn = R(0f, 6f);
            Vector3 Stem(float k) => new Vector3(Mathf.Cos(turn) * bend * Mathf.Sin(k * 3f), high * k, Mathf.Sin(turn) * bend * Mathf.Sin(k * 3f));
            s.Tube(new[] { Stem(0f), Stem(0.05f), Stem(0.16f), Stem(0.45f), Stem(0.75f), Stem(1f) }, new[] { 0.55f, 0.36f, 0.25f, 0.2f, 0.17f, 0.12f },
                (k, o) => Own(Color.Lerp(bark * 0.6f, bark, k) * (0.8f + 0.35f * Mathf.Cos(Mathf.Atan2(o.z, o.x) * 6f + k * 3f)), 0f), 14, 3);
            var c = leaf;
            int bunches = 5;
            for (int i = 0; i < bunches; i++)
            {
                float a = i * 2.2f + turn, r = i == 0 ? R(1.35f, 1.6f) : R(0.9f, 1.25f), o = i == 0 ? 0f : R(0.9f, 1.25f);
                var mid = Stem(1f) + new Vector3(Mathf.Cos(a) * o, i == 0 ? 0.75f : R(-0.35f, 0.5f), Mathf.Sin(a) * o);
                if (i > 0) s.Tube(new[] { Stem(0.6f + 0.06f * i), Vector3.Lerp(Stem(0.8f), mid, 0.5f), mid }, new[] { 0.1f, 0.075f, 0.04f }, (k, w) => Own(bark * 0.75f, 0f), 6, 2);
                var far = Island.Bunches(i + which);
                float Light(Vector3 d) => Mathf.Lerp(0.42f, 1.12f, Mathf.Clamp01(d.y * 0.5f + 0.55f));
                // A round heart, and leaves standing out all over it.
                s.Ball(mid, new Vector3(r, r * 0.82f, r) * 0.8f, d => Own(c * Light(d) * 0.72f, 0.05f), 16, 10);
                for (int j = 0; j < 330; j++)
                {
                    float y = R(-0.75f, 1f), b = R(0f, 6.2832f), q = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                    var d = new Vector3(Mathf.Cos(b) * q, y, Mathf.Sin(b) * q);
                    var foot = mid + Vector3.Scale(d, new Vector3(r, r * 0.82f, r)) * far(d) * 0.86f;
                    var across = Vector3.Cross(d, new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f))).normalized;
                    var tip = (d + Vector3.down * R(0f, 0.5f) + across * R(-0.7f, 0.7f)).normalized * R(0.24f, 0.4f);
                    float w = R(0.055f, 0.09f), own = Light(d) * R(0.82f, 1.2f);
                    s.Patch(2, 1, (u, v) => foot + tip * u + across * (v - 0.5f) * 2f * w * (u < 0.01f ? 0.25f : u < 0.6f ? 1f : 0.05f), (u, v) => Own(Color.Lerp(c, Color.white, 0.12f * u) * own, 0.05f + 0.12f * u));
                }
            }
        }
    }
}

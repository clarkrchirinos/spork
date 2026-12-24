using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using UnityEngine;
using Ink = Spork.Creature.Sculpt.Ink;

namespace Spork.FishStage
{
    /// Small life that only makes the bay feel alive: shoals of tiny fish that scatter when a bigger one comes near, and
    /// jellyfish drifting along. Nothing here can be eaten, bitten or bumped into. Each shoal is one mesh, and its fish are moved
    /// about by its shader; only the shoal itself is steered here.
    public class SeaLife : MonoBehaviour
    {
        public const int ShoalCount = 11, FishInShoal = 64, JellyCount = 16;
        /// How near something has to come before a shoal scatters, how fast it swims (m/s), and how far off it is still drawn.
        public const float Shy = 6.5f, Pace = 1.5f, Hurry = 6f, Sight = 70f;
        /// Kept away from the start and the cave (m), so nothing gets in the way there.
        public const float Clear = 13f;

        public class Shoal
        {
            public Transform at;
            public Material look;
            public MeshRenderer drawn;
            public Vector3 way, goal;
            /// 0 calm and close together .. 1 scattered.
            public float fright;
        }

        public readonly List<Shoal> shoals = new List<Shoal>();
        public readonly List<Transform> jellies = new List<Transform>();
        Bay bay;
        // (Its own dice, so nothing else in the game changes.)
        readonly System.Random rnd = new System.Random(61);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        static readonly int Spread = Shader.PropertyToID("_Spread"), Hurrying = Shader.PropertyToID("_Hurry"), Back = Shader.PropertyToID("_BaseColor"), Stripe = Shader.PropertyToID("_Stripe");
        static readonly Color[] Backs = { new Color(0.16f, 0.42f, 0.62f), new Color(0.95f, 0.5f, 0.16f), new Color(0.2f, 0.62f, 0.72f), new Color(0.92f, 0.76f, 0.2f), new Color(0.5f, 0.36f, 0.78f) };
        static readonly Color[] Stripes = { new Color(0.95f, 0.85f, 0.35f), new Color(1f, 0.96f, 0.9f), new Color(0.9f, 0.3f, 0.35f), new Color(0.25f, 0.4f, 0.85f), new Color(0.98f, 0.7f, 0.85f) };
        static readonly Color[] Jellies = { new Color(0.95f, 0.55f, 0.78f), new Color(0.65f, 0.6f, 1f), new Color(1f, 0.78f, 0.5f), new Color(0.6f, 0.92f, 0.95f) };

        public void Init(Bay b)
        {
            bay = b;
            for (int i = 0; i < ShoalCount; i++)
            {
                var go = new GameObject("shoal");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = ShoalMesh();
                var s = new Shoal { at = go.transform, drawn = go.AddComponent<MeshRenderer>(), look = new Material(Sea.Look("SeaShoal")) };
                s.look.SetColor(Back, Backs[i % Backs.Length]);
                s.look.SetColor(Stripe, Stripes[i % Stripes.Length]);
                s.drawn.sharedMaterial = s.look;
                s.drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                // (The first two are to be seen at once.)
                s.at.position = i == 0 ? Room(Bay.StartSpot + new Vector3(-11f, 3f, 17f)) : i == 1 ? Room(Bay.StartSpot + new Vector3(15f, 2f, 24f)) : Somewhere();
                s.way = Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward;
                s.goal = Somewhere();
                s.at.rotation = Quaternion.LookRotation(s.way);
                shoals.Add(s);
            }
            for (int i = 0; i < JellyCount; i++)
            {
                var go = new GameObject("jellyfish");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = JellyMesh(i % Jellies.Length);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = Sea.Look("SeaJelly");
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.transform.position = Somewhere();
                go.transform.localScale = Vector3.one * R(0.7f, 1.6f);
                go.transform.rotation = Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f));
                jellies.Add(go.transform);
            }
        }

        void OnDestroy() { foreach (var s in shoals) CellAssets.Kill(s.look); }

        /// Out of the sand, the rocks and the air.
        Vector3 Room(Vector3 p)
        {
            float floor = Bay.SeabedY(p.x, p.z) + 2.6f, top = Bay.WaterY - 2.2f;
            p.y = floor < top ? Mathf.Clamp(p.y, floor, top) : top;
            return p;
        }

        bool Good(Vector3 p, float room) =>
            Bay.SeabedY(p.x, p.z) < -7f && !bay.Blocked(p, room) && Flat(p, Bay.StartSpot) > Clear && Flat(p, new Vector3(Bay.CaveSpot.x, 0f, Bay.CaveSpot.y)) > Clear;
        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        Vector3 Somewhere()
        {
            for (int tries = 0; ; tries++)
            {
                var p = new Vector3(R(-Bay.HalfWidth + 16f, Bay.HalfWidth - 16f), 0f, R(Bay.DeepZ + 14f, Bay.ShoreZ - 40f));
                p = Room(new Vector3(p.x, Mathf.Lerp(Bay.SeabedY(p.x, p.z), Bay.WaterY, R(0.15f, 0.9f)), p.z));
                if (tries > 200 || Good(p, 2.4f)) return p;
            }
        }

        /// scared: whoever they keep away from.
        public void Step(float dt, Vector3 scared, Vector3 eye)
        {
            foreach (var s in shoals)
            {
                var p = s.at.position;
                var off = p - scared;
                float gap = off.magnitude;
                s.fright = Mathf.MoveTowards(s.fright, gap < Shy ? 1f : 0f, dt * (gap < Shy ? 5f : 0.4f));
                if ((s.goal - p).magnitude < 4f) s.goal = Somewhere();
                var to = (s.goal - p).normalized;
                if (s.fright > 0.02f) to = Vector3.Lerp(to, (gap > 0.01f ? off / gap : s.way) + Vector3.up * 0.15f, s.fright).normalized;
                // (They steer round rocks: a rock ahead turns them upward.)
                if (bay.Blocked(p + s.way * 4f, 2f)) to = (to + Vector3.up * 1.6f).normalized;
                s.way = Vector3.RotateTowards(s.way, to, dt * Mathf.Lerp(0.6f, 3.5f, s.fright), 0f);
                s.way.y = Mathf.Clamp(s.way.y, -0.45f, 0.45f);
                s.at.SetPositionAndRotation(Room(p + s.way.normalized * (Mathf.Lerp(Pace, Hurry, s.fright) * dt)), Quaternion.LookRotation(s.way));
                s.drawn.enabled = (p - eye).sqrMagnitude < Sight * Sight;
                s.look.SetFloat(Spread, 1f + s.fright * 0.9f);
                s.look.SetFloat(Hurrying, s.fright);
            }
        }

        /// Little fish (each about 1 long, heading along z) that all begin in the middle; TEXCOORD1 has each one's own numbers.
        static Mesh ShoalMesh() => MeshKit.CachedMesh("shoal", () =>
        {
            var rnd = new System.Random(8);
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var own = new List<Vector4>();
            var t = new List<int>();
            // Along the body: where, how tall, how wide.
            var rows = new[] { new Vector3(0.5f, 0.02f, 0.015f), new Vector3(0.32f, 0.13f, 0.075f), new Vector3(0.08f, 0.2f, 0.1f), new Vector3(-0.2f, 0.12f, 0.055f), new Vector3(-0.36f, 0.04f, 0.018f) };
            const int sides = 6;
            for (int f = 0; f < FishInShoal; f++)
            {
                // Spread through a ball, more of them near its middle.
                Vector3 d;
                do d = new Vector3((float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 2f - 1f, (float)rnd.NextDouble() * 2f - 1f); while (d.sqrMagnitude > 1f);
                var me = new Vector4(d.x, d.y, d.z, (float)rnd.NextDouble());
                void Add(Vector3 p, Vector3 normal) { v.Add(p); n.Add(normal); own.Add(me); }
                int k = v.Count;
                foreach (var r in rows)
                    for (int i = 0; i < sides; i++)
                    {
                        float a = i * 2f * Mathf.PI / sides;
                        Add(new Vector3(Mathf.Sin(a) * r.z, Mathf.Cos(a) * r.y, r.x), new Vector3(Mathf.Sin(a) * 1.6f, Mathf.Cos(a), 0.15f).normalized);
                    }
                for (int j = 0; j < rows.Length - 1; j++)
                    for (int i = 0; i < sides; i++)
                    {
                        int a = k + j * sides + i, b = k + j * sides + (i + 1) % sides;
                        t.Add(a); t.Add(a + sides); t.Add(b); t.Add(b); t.Add(a + sides); t.Add(b + sides);
                    }
                // The tail, and a fin on its back.
                int e = v.Count;
                foreach (var p in new[] { new Vector3(0f, 0f, -0.33f), new Vector3(0f, 0.17f, -0.56f), new Vector3(0f, 0f, -0.47f), new Vector3(0f, -0.17f, -0.56f), new Vector3(0f, 0.17f, 0.12f), new Vector3(0f, 0.27f, -0.06f), new Vector3(0f, 0.12f, -0.16f) }) Add(p, Vector3.right);
                foreach (int i in new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6 }) t.Add(e + i);
            }
            var m = new Mesh();
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(1, own);
            m.SetTriangles(t, 0);
            m.bounds = new Bounds(Vector3.zero, new Vector3(12f, 7f, 14f));
            return m;
        });

        /// A bell with arms under it. Colour a: 0 on the bell, then how far down an arm (0..1).
        static Mesh JellyMesh(int look) => Sculpt.Cached("jelly" + look, s =>
        {
            var rnd = new System.Random(look * 5 + 2);
            float F(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var c = Jellies[look].linear;
            Ink Clear(Color q, float down) => new Ink { paint = new Color(q.r, q.g, q.b, down) };
            s.at = Matrix4x4.Rotate(Quaternion.Euler(-90f, 0f, 0f));
            s.Lathe(new[] { new Vector2(0.42f, 0f), new Vector2(0.39f, 0.2f), new Vector2(0.26f, 0.39f), new Vector2(0.06f, 0.47f), new Vector2(-0.05f, 0.45f), new Vector2(0.04f, 0.36f), new Vector2(0.18f, 0.24f), new Vector2(0.25f, 0f) },
                k => Clear(Color.Lerp(c, Color.white, k < 0.5f ? 0.25f * (1f - k) : 0.5f), 0f), 26, 3);
            s.at = Matrix4x4.identity;
            for (int i = 0; i < 5; i++)
            {
                // The frilly arms in the middle.
                float a = i * 1.2566f, far = 0.09f, len = F(0.8f, 1.15f), ph = F(0f, 6f);
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var side = new Vector3(-d.z, 0f, d.x);
                s.Sheet(14, 2, (u, v) => d * (far + 0.05f * Mathf.Sin(u * 9f + ph)) + Vector3.up * (0.16f - len * u) + side * ((v - 0.5f) * 0.13f * (1f - u * 0.8f) + 0.03f * Mathf.Sin(u * 15f + ph)), (u, v) => Clear(Color.Lerp(c, Color.white, 0.45f), Mathf.Max(0.02f, u)));
            }
            for (int i = 0; i < 16; i++)
            {
                // The thin ones round the edge.
                float a = i * 0.3927f, len = F(0.9f, 1.7f), ph = F(0f, 6f);
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 At(float k) => d * (0.44f - 0.12f * k + 0.05f * Mathf.Sin(k * 7f + ph)) + Vector3.up * (-0.03f - len * k);
                s.Tube(new[] { At(0f), At(0.33f), At(0.66f), At(1f) }, new[] { 0.011f, 0.009f, 0.007f, 0.003f }, (k, o) => Clear(Color.Lerp(c, Color.white, 0.3f), Mathf.Max(0.02f, k)), 4, 3, 1f, false);
            }
        });
    }
}

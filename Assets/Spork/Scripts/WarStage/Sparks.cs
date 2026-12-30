using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// What flies about when somebody shoots: the star of the flash, sparks, and chips of whatever was hit. All in one mesh.
    public class Sparks : MonoBehaviour
    {
        struct Bit
        {
            /// along: which way it points while it stays where it is.
            public Vector3 at, way, along;
            public float age, life, wide, tall, fall;
            public Color color;
            public bool chip;
        }

        /// At most this many at once; then no more come.
        public const int Most = 260;
        /// How high the ground is, for chips to land on.
        public System.Func<float, float, float> ground = Island.Height;
        readonly List<Bit> bits = new List<Bit>();
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector3> cards = new List<Vector3>();
        readonly List<int> tris = new List<int>();
        // (Its own dice, so that the rest of the game rolls the same numbers with or without it.)
        readonly System.Random dice = new System.Random(11);
        Mesh mesh;
        MeshRenderer drawn;
        Camera cam;

        public int Count => bits.Count;
        float R(float a, float b) => a + (float)dice.NextDouble() * (b - a);
        Vector3 Any() => new Vector3(R(-1f, 1f), R(-1f, 1f), R(-1f, 1f));

        public static Sparks Make(Camera cam)
        {
            var s = new GameObject("Sparks").AddComponent<Sparks>();
            s.cam = cam;
            s.mesh = new Mesh { name = "sparks", hideFlags = HideFlags.DontSave };
            s.mesh.MarkDynamic();
            s.gameObject.AddComponent<MeshFilter>().sharedMesh = s.mesh;
            s.drawn = s.gameObject.AddComponent<MeshRenderer>();
            s.drawn.sharedMaterial = Sea.Look("WarSparks");
            s.drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s.drawn.receiveShadows = false;
            s.drawn.enabled = false;
            return s;
        }

        void OnDestroy() => CellAssets.Kill(mesh);

        void Add(Bit b) { if (bits.Count < Most) bits.Add(b); }

        /// The flash of a gun: long flames ahead, short ones all round, and a few sparks. size: 1 is a pistol before your eyes.
        public void Flash(Vector3 at, Vector3 way, float size)
        {
            Vector3 side = Vector3.Cross(way, Vector3.up).normalized, up = Vector3.Cross(side, way);
            float turn = R(0f, 6.28f);
            for (int i = 0; i < 6; i++)
            {
                float a = turn + i * 1.047f + R(-0.25f, 0.25f);
                Add(new Bit { at = at, along = (side * Mathf.Cos(a) + up * Mathf.Sin(a) + way * 0.55f).normalized, life = R(0.045f, 0.07f), wide = 0.026f * size, tall = R(0.12f, 0.24f) * size, color = new Color(1f, 0.56f, 0.16f, 0.9f) });
            }
            for (int i = 0; i < 3; i++) Add(new Bit { at = at, along = (way + Any() * 0.12f).normalized, life = R(0.05f, 0.08f), wide = R(0.04f, 0.06f) * size, tall = R(0.3f, 0.5f) * size, color = new Color(1f, 0.66f, 0.25f, 1f) });
            for (int i = 0; i < 9; i++) Add(new Bit { at = at, way = way * R(5f, 13f) + Any() * 2.4f, life = R(0.12f, 0.34f), wide = 0.006f * size, tall = 0.024f, fall = 7f, color = new Color(1f, 0.6f, 0.2f, 1f) });
        }

        /// The light a shot leaves behind on its way.
        public void Trail(Vector3 from, Vector3 to, float wide)
        {
            var way = to - from;
            float far = way.magnitude;
            if (far < 1.5f) return;
            way /= far;
            float tall = Mathf.Min(far * 0.6f, 9f);
            Add(new Bit { at = from + way * 0.4f, way = way * ((far - 0.4f) / 0.07f), along = way, life = 0.07f, wide = wide, tall = -tall, color = new Color(1f, 0.75f, 0.4f, 0.75f) });
        }

        /// The sun on something that shines: a small star for a moment.
        public void Glint(Vector3 at, float size, Color color)
        {
            var t = cam.transform;
            float turn = R(-0.3f, 0.3f);
            for (int i = 0; i < 4; i++)
            {
                float a = turn + i * Mathf.PI * 0.5f;
                Add(new Bit { at = at, along = t.right * Mathf.Cos(a) + t.up * Mathf.Sin(a), life = R(0.3f, 0.42f), wide = size * 0.13f, tall = size * (i % 2 == 0 ? 0.6f : 1f), color = color });
            }
        }

        /// Light bursts out all round where a fist lands, and a thin ring runs away from it. (way: away from your eyes.)
        public void Smack(Vector3 at, Vector3 way, float size)
        {
            Vector3 side = Vector3.Cross(Vector3.up, way).normalized, up = Vector3.Cross(way, side);
            Vector3 Out(float a) => side * Mathf.Cos(a) + up * Mathf.Sin(a);
            float turn = R(0f, 6.28f);
            // Long rays and short ones, white near the fist and golden further out.
            for (int i = 0; i < 18; i++)
            {
                float a = turn + i * 0.349f + R(-0.1f, 0.1f), far = i % 3 == 0 ? R(0.42f, 0.6f) : R(0.2f, 0.32f);
                var to = (Out(a) - way * R(0f, 0.35f)).normalized;
                Add(new Bit { at = at + Out(a) * 0.05f, along = to, life = R(0.1f, 0.17f), wide = R(0.018f, 0.03f) * size, tall = far * size, color = new Color(1f, 0.68f, 0.24f, 0.95f) });
                Add(new Bit { at = at + Out(a) * 0.05f, along = to, life = R(0.07f, 0.11f), wide = 0.014f * size, tall = far * 0.6f * size, color = new Color(1f, 0.97f, 0.86f, 1f) });
            }
            for (int i = 0; i < 30; i++)
            {
                float a = i * Mathf.PI * 2f / 30f;
                Add(new Bit { at = at + Out(a) * 0.12f * size, way = Out(a) * 2.6f * size, along = Out(a + Mathf.PI * 0.5f), life = 0.2f, wide = 0.0065f * size, tall = 0.12f * size, color = new Color(1f, 0.94f, 0.8f, 0.6f) });
            }
            for (int i = 0; i < 16; i++) Add(new Bit { at = at, way = Out(R(0f, 6.28f)) * R(1.6f, 4.6f) - way * R(0.2f, 1.6f), life = R(0.18f, 0.42f), wide = 0.0055f, tall = 0.016f, fall = 7f, color = new Color(1f, R(0.62f, 0.86f), 0.34f, 1f) });
        }

        /// Thin lines of air beside something that rushes this way.
        public void Rush(Vector3 at, Vector3 way, float round)
        {
            Vector3 side = Vector3.Cross(Vector3.up, way).normalized, up = Vector3.Cross(way, side);
            for (int i = 0; i < 7; i++)
            {
                float a = R(0f, 6.28f), r = round * R(1.12f, 1.7f);
                Add(new Bit { at = at + (side * Mathf.Cos(a) + up * Mathf.Sin(a)) * r - way * R(0f, 0.12f), way = way * 1.4f, along = -way, life = R(0.09f, 0.15f), wide = 0.0032f, tall = R(0.16f, 0.32f), color = new Color(1f, 1f, 1f, 0.5f) });
            }
        }

        /// Chips that fly off where a shot lands, back towards where it came from, and sparks if it was hard.
        public void Chips(Vector3 at, Vector3 back, int count, Color color, float speed = 3f, bool hot = false)
        {
            for (int i = 0; i < count; i++)
            {
                var c = color * R(0.7f, 1.2f);
                c.a = 1f;
                float s = R(0.012f, 0.034f);
                Add(new Bit { at = at, way = (back * R(0.4f, 1.2f) + Any() * 0.8f + Vector3.up * R(0.2f, 1.3f)) * speed, life = R(0.45f, 0.95f), wide = s, tall = s * R(1.4f, 3f), fall = 12f, color = c, chip = true });
            }
            if (hot) for (int i = 0; i < 8; i++) Add(new Bit { at = at, way = (back * R(0.3f, 1.2f) + Any()) * R(3f, 7f), life = R(0.1f, 0.3f), wide = 0.009f, tall = 0.03f, fall = 8f, color = new Color(1f, 0.7f, 0.3f, 1f) });
        }

        public void Step(float dt)
        {
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                b.age += dt;
                if (b.age >= b.life) { bits.RemoveAt(i); continue; }
                b.way.y -= b.fall * dt;
                b.at += b.way * dt;
                // (Chips bounce once or twice and lie still.)
                if (b.chip && b.way.y < 0f && b.at.y < ground(b.at.x, b.at.z) + 0.01f) { b.at.y = ground(b.at.x, b.at.z) + 0.01f; b.way = new Vector3(b.way.x * 0.4f, -b.way.y * 0.3f, b.way.z * 0.4f); }
                bits[i] = b;
            }
            Draw();
        }

        void Draw()
        {
            if (drawn.enabled != bits.Count > 0) drawn.enabled = bits.Count > 0;
            if (bits.Count == 0 || cam == null) return;
            verts.Clear(); colors.Clear(); cards.Clear(); tris.Clear();
            var eye = cam.transform.position;
            foreach (var b in bits)
            {
                float k = b.age / b.life, speed = b.way.magnitude;
                bool still = b.along != Vector3.zero;
                // A spark is as long as it is fast.
                var along = still ? b.along : speed > 0.01f ? b.way / speed : Vector3.up;
                if (b.chip) along = Quaternion.AngleAxis(b.age * 900f + b.life * 5000f, new Vector3(b.wide, 0.02f, b.tall).normalized) * along;
                // (What a shot leaves behind grows out of the gun.)
                float tall = still && b.tall < 0f ? -Mathf.Min(-b.tall, speed * b.age) : still || b.chip ? b.tall * (still ? 0.6f + 0.4f * Mathf.Sqrt(k) : 1f) : b.tall + speed * 0.028f;
                var side = Vector3.Cross(along, b.at - eye).normalized * (b.wide * (b.chip ? 0.5f : 1f - 0.5f * k));
                var c = b.color;
                c.a *= b.chip ? Mathf.Clamp01((1f - k) * 4f) : 1f - k * k;
                int n = verts.Count;
                verts.Add(b.at - side); verts.Add(b.at + side); verts.Add(b.at + along * tall - side); verts.Add(b.at + along * tall + side);
                float kind = b.chip ? 0f : 1f;
                cards.Add(new Vector3(-1f, 0f, kind)); cards.Add(new Vector3(1f, 0f, kind)); cards.Add(new Vector3(-1f, 1f, kind)); cards.Add(new Vector3(1f, 1f, kind));
                for (int i = 0; i < 4; i++) colors.Add(c);
                tris.Add(n); tris.Add(n + 1); tris.Add(n + 2); tris.Add(n + 1); tris.Add(n + 3); tris.Add(n + 2);
            }
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetUVs(0, cards);
            mesh.SetTriangles(tris, 0);
        }
    }
}

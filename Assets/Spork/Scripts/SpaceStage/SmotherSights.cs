using System.Collections.Generic;
using Spork.Cell;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.SpaceStage
{
    /// What things of the Smother are made of: ropes wound round one another, tufts with lamps on stalks, its roots, its knot and its heart.
    public static partial class SmotherShapes
    {
        /// Paint for a lamp of it (its shader lets it shine).
        static readonly Color Lamp = new Color(1f, 0.97f, 0.92f);
        static Works Felt(this Works w) => w.Of(Craft.Kind.Cloth, Color.white);
        static Works Lamps(this Works w) => w.Of(Craft.Kind.Crystal, Lamp, true);

        /// Of its own: how it covers things (see _Felt in Works.shader), and how big its folds are.
        public static Material Look(int sort, float size = 1f)
        {
            var m = new Material(Sea.Look("Works")) { name = "smother", hideFlags = HideFlags.DontSave };
            m.SetFloat("_Felt", sort);
            m.SetFloat("_FeltSize", size);
            return m;
        }

        /// One rope along a way (t from 0 to 1), as thick there as told.
        public static void Rope(Works w, System.Func<float, Vector3> way, System.Func<float, float> thick, int along, int round = 8)
        {
            const float e = 0.004f;
            w.Felt();
            w.Skin(round, along, (u, v) =>
            {
                var d = way(Mathf.Min(1f, v + e)) - way(Mathf.Max(0f, v - e));
                var x = Vector3.Cross(d, Mathf.Abs(d.normalized.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                var y = Vector3.Cross(d, x).normalized;
                float a = u * 2f * Mathf.PI;
                return way(v) + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * thick(v);
            }, way);
        }

        /// A flat black clump, as at the ends of boughs.
        public static void Lump(Works w, Vector3 at, Vector3 size) => w.Felt().Ball(at, size, 9, 5);

        /// Several ropes wound round one another: a great strand.
        public static void Strand(Works w, System.Func<float, Vector3> way, System.Func<float, float> thick, int ropes, float turns, int along, int round, float own)
        {
            const float e = 0.004f;
            for (int i = 0; i < ropes; i++)
            {
                float at = i * 2f * Mathf.PI / ropes, size = 0.42f + 0.2f * Mathf.Repeat(own * 7.3f + i * 0.37f, 1f);
                Vector3 On(float t)
                {
                    var d = way(Mathf.Min(1f, t + e)) - way(Mathf.Max(0f, t - e));
                    var x = Vector3.Cross(d, Mathf.Abs(d.normalized.y) > 0.95f ? Vector3.right : Vector3.up).normalized;
                    var y = Vector3.Cross(d, x).normalized;
                    float a = at + turns * 2f * Mathf.PI * t + 0.8f * Mathf.Sin(t * 9f + i * 2f + own), r = thick(t) * (0.62f + 0.22f * Mathf.Sin(t * 14f + i * 1.7f));
                    return way(t) + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * r;
                }
                Rope(w, On, t => thick(t) * size, along, round);
            }
        }

        /// A bundle on the ground, with a few lamps on stalks.
        public static void Tuft(Works w, Vector3 at, float r, System.Random dice, int lamps)
        {
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            w.Felt().Ball(at + Vector3.up * r * 0.12f, new Vector3(r, r * R(0.5f, 0.8f), r * R(0.8f, 1.1f)), 12, 7);
            for (int i = 0; i < 2; i++) { float a = R(0f, 6.28f); w.Felt().Ball(at + new Vector3(Mathf.Cos(a), 0.1f, Mathf.Sin(a)) * r * 0.8f, Vector3.one * r * R(0.35f, 0.6f), 9, 6); }
            for (int i = 0; i < lamps; i++)
            {
                float a = R(0f, 6.28f), high = r * R(1f, 1.9f) + 0.25f;
                var foot = at + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r * R(0.2f, 0.7f);
                var top = foot + new Vector3(R(-0.3f, 0.3f) * high, high, R(-0.3f, 0.3f) * high);
                var mid = Vector3.Lerp(foot, top, 0.5f) + new Vector3(R(-0.2f, 0.2f), 0f, R(-0.2f, 0.2f)) * high;
                float thick = 0.035f + r * 0.035f;
                Rope(w, t => Vector3.Lerp(Vector3.Lerp(foot, mid, t), Vector3.Lerp(mid, top, t), t), t => thick * (1.3f - 0.6f * t), 5, 5);
                w.Lamps().Ball(top, Vector3.one * thick * 2.4f, 8, 6);
            }
        }

        // ---------- Its vines ----------

        /// A bulb that hangs or stands at the end of a stalk (way: where it points): pale and round, in a black cup with little teeth. Some are still shut, and black.
        static void Bulb(Works w, Vector3 at, Vector3 way, float r, bool shut)
        {
            w.at = Matrix4x4.TRS(at, Quaternion.FromToRotation(Vector3.up, way), Vector3.one * r);
            if (shut) w.Felt().Ball(Vector3.up * 0.75f, new Vector3(0.62f, 1.05f, 0.62f), 8, 6);
            else w.Lamps().Ball(Vector3.up * 0.95f, new Vector3(1f, 1.12f, 1f), 12, 9);
            w.Felt().Ball(Vector3.up * 0.12f, new Vector3(0.7f, 0.42f, 0.7f), 8, 5);
            for (int i = 0; i < 4 && !shut; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                w.at = Matrix4x4.TRS(at, Quaternion.FromToRotation(Vector3.up, way) * Quaternion.Euler(0f, i * 90f, 0f) * Quaternion.Euler(0f, 0f, -24f), Vector3.one * r);
                w.Felt().Ball(new Vector3(0.52f, 0.62f, 0f), new Vector3(0.13f, 0.6f, 0.26f), 5, 5);
            }
            w.at = Matrix4x4.identity;
        }
        /// A thick, pointed leaf.
        static void Leaf(Works w, Vector3 at, Vector3 way, float len)
        {
            w.at = Matrix4x4.TRS(at + way.normalized * len * 0.46f, Quaternion.LookRotation(way, Vector3.up), new Vector3(len * 0.2f, len * 0.045f, len * 0.5f));
            w.Felt().Ball(Vector3.zero, Vector3.one, 6, 5);
            w.at = Matrix4x4.identity;
        }
        /// A thin tendril that rolls itself up.
        static void Curl(Works w, Vector3 at, Vector3 out_, float r, float thick)
        {
            var x = out_.normalized;
            Rope(w, t => { float a = -1.57f + t * 9f, k = r * (1f - 0.82f * t); return at + x * (r * 0.9f * Mathf.Min(1f, t * 3f) + Mathf.Cos(a) * k) + Vector3.up * (r + Mathf.Sin(a) * k); }, t => thick * (1f - 0.75f * t), 18, 4);
        }

        /// A vine along these points: thickest where it begins, with leaves, curls and bulbs on it. hangs: its bulbs hang down from it.
        public static void Vine(Works w, IReadOnlyList<Vector3> on, float thick, System.Random dice, bool hangs, float bulbs)
        {
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            int n = on.Count - 1;
            Vector3 At(float t)
            {
                float k = Mathf.Clamp01(t) * n;
                int i = Mathf.Min((int)k, n - 1);
                k -= i;
                Vector3 a = on[Mathf.Max(0, i - 1)], b = on[i], c = on[i + 1], d = on[Mathf.Min(n, i + 2)];
                return 0.5f * (2f * b + (c - a) * k + (2f * a - 5f * b + 4f * c - d) * k * k + (3f * b - a - 3f * c + d) * k * k * k);
            }
            float Thick(float t) => thick * (1f - 0.72f * t) * (1f + 0.16f * Mathf.Sin(t * n * 4.1f));
            Rope(w, At, Thick, n * 3, 7);
            // (A second, thinner one winds round it.)
            float turns = n * 0.7f, began = R(0f, 6f);
            Rope(w, t =>
            {
                var d = At(t + 0.01f) - At(t - 0.01f);
                var x = Vector3.Cross(d, Mathf.Abs(d.normalized.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                float a = began + turns * 6.283f * t;
                return At(t) + (x * Mathf.Cos(a) + Vector3.Cross(d, x).normalized * Mathf.Sin(a)) * Thick(t) * 1.15f;
            }, t => Thick(t) * 0.42f, n * 4, 5);
            float len = 0f;
            for (int i = 0; i < n; i++) len += (on[i + 1] - on[i]).magnitude;
            int leaves = Mathf.RoundToInt(len * 1.5f), many = Mathf.Max(1, Mathf.RoundToInt(len * bulbs)), curls = Mathf.RoundToInt(len * 0.35f);
            Vector3 Side(float t, float up) { var d = At(t + 0.02f) - At(t - 0.02f); var s = Vector3.Cross(d, Vector3.up); if (s.sqrMagnitude < 1e-6f) s = Vector3.right; return (s.normalized * (dice.Next(2) == 0 ? 1f : -1f) + d.normalized * R(-0.3f, 0.8f) + Vector3.up * up).normalized; }
            for (int i = 0; i < leaves; i++) { float t = (i + R(0.1f, 0.9f)) / leaves; Leaf(w, At(t), Side(t, R(0.25f, 0.9f)), R(0.28f, 0.55f) * (0.6f + thick * 3f)); }
            for (int i = 0; i < curls; i++) { float t = R(0.1f, 1f); var s = Side(t, 0f); s.y = 0f; Curl(w, At(t), s, R(0.12f, 0.24f) * (0.6f + thick * 3f), thick * 0.22f); }
            for (int i = 0; i < many; i++)
            {
                float t = (i + R(0.25f, 0.95f)) / many, big = R(0.075f, 0.2f) * (0.7f + thick * 2.4f), stalk = R(0.2f, 0.65f) * (hangs ? 1.5f : 0.8f);
                var from = At(t);
                var way = hangs ? new Vector3(R(-0.12f, 0.12f), -1f, R(-0.12f, 0.12f)).normalized : Side(t, R(1.1f, 2.4f));
                var to = from + way * stalk;
                var bend = Vector3.Lerp(from, to, 0.5f) + new Vector3(R(-0.12f, 0.12f), 0f, R(-0.12f, 0.12f)) * stalk;
                Rope(w, k => Vector3.Lerp(Vector3.Lerp(from, bend, k), Vector3.Lerp(bend, to, k), k), k => thick * Mathf.Lerp(0.3f, 0.17f, k), 5, 4);
                Bulb(w, to, (to - bend).normalized, big, R(0f, 1f) < 0.24f);
            }
        }

        /// A tree that is nothing but vines: some of them wound into a trunk, and its crown hangs down all round, full of bulbs.
        public static void VineTree(Works w, Vector3 at, float high, System.Random dice)
        {
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            float own = R(0f, 9f), turn = R(0f, 6.283f), lean = high * R(0.06f, 0.16f);
            var x = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
            Vector3 Up(float t) => at + Vector3.up * (high * 0.72f * t - 0.5f) + x * (lean * Mathf.Sin(t * 2.8f));
            Strand(w, Up, t => high * 0.075f * (1f + 1.1f * Mathf.Exp(-t * 11f) + 0.5f * Mathf.Exp((t - 1f) * 9f)), 5, 1.4f, 22, 7, own);
            for (int i = 0; i < 5; i++)
            {
                float a = turn + i * 1.2566f + R(-0.2f, 0.2f);
                var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Rope(w, t => at + o * (high * (0.05f + 0.24f * t)) + Vector3.up * (high * 0.08f * (1f - t) * (1f - t) - 0.35f * t), t => high * 0.03f * (1f - 0.8f * t), 7, 6);
            }
            var top = Up(1f);
            for (int i = 0, n = 9; i < n; i++)
            {
                float a = turn + i * 6.283f / n + R(-0.25f, 0.25f), far = high * R(0.26f, 0.5f), up = high * R(0.12f, 0.3f), low = Mathf.Max(at.y + 2.2f, top.y - high * R(0.2f, 0.45f));
                var o = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var on = new List<Vector3>();
                for (int k = 0; k <= 6; k++)
                {
                    float t = k / 6f;
                    var p = top + o * (far * Mathf.Sin(t * 1.75f));
                    p.y = t < 0.45f ? top.y + up * Mathf.Sin(t / 0.45f * 1.571f) : Mathf.Lerp(top.y + up, low, Mathf.Pow((t - 0.45f) / 0.55f, 1.4f));
                    on.Add(p);
                }
                Vine(w, on, high * 0.02f, dice, true, 0.75f);
            }
        }

        /// A shoot that stands by itself, rolls its tip up, and carries a big bulb in it.
        public static void Shoot(Works w, Vector3 at, float high, System.Random dice)
        {
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            float turn = R(0f, 6.283f), r = high * 0.2f, lean = high * R(0.1f, 0.3f), thick = 0.05f + high * 0.034f;
            var x = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
            Vector3 Way(float t)
            {
                if (t < 0.6f) { float k = t / 0.6f; return at + Vector3.up * (high * k - 0.15f) + x * (lean * k * k + 0.08f * high * Mathf.Sin(k * 6.283f)); }
                float a = Mathf.PI - (t - 0.6f) / 0.4f * 6.6f, s = r * (1f - 0.62f * (t - 0.6f) / 0.4f);
                return at + Vector3.up * (high - 0.15f + Mathf.Sin(a) * s) + x * (lean + r + Mathf.Cos(a) * s);
            }
            Rope(w, Way, t => thick * (1f - 0.7f * t), 34, 7);
            Bulb(w, Way(1f), Vector3.down, high * 0.085f, false);
            for (int i = 0; i < 6; i++) { float t = R(0.05f, 0.5f), a = R(0f, 6.283f); Leaf(w, Way(t), new Vector3(Mathf.Cos(a), R(0.4f, 1.1f), Mathf.Sin(a)), high * R(0.16f, 0.26f)); }
            for (int i = 0; i < 2; i++) { float a = R(0f, 6.283f); Curl(w, Way(R(0.15f, 0.45f)), new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), high * 0.07f, thick * 0.25f); }
        }

        /// A root: ropes that come out of the ground, wind round one another, and hold up a lamp.
        public static Mesh Root(int number)
        {
            var w = new Works();
            var dice = new System.Random(number * 7 + 5);
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            float high = 3.1f;
            Strand(w, t => new Vector3(0.35f * Mathf.Sin(t * 4f + number), high * t - 0.4f, 0.35f * Mathf.Cos(t * 3f + number) - 0.35f), t => Mathf.Lerp(0.85f, 0.42f, t), 4, 0.9f, 16, 8, number);
            for (int i = 0; i < 7; i++)
            {
                float a = i * 0.9f + R(-0.2f, 0.2f), far = R(2.2f, 4f);
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Rope(w, t => d * (0.4f + far * t) + Vector3.up * (0.75f * Mathf.Sin(Mathf.PI * (0.35f + t * 0.8f)) - 0.12f), t => Mathf.Lerp(0.34f, 0.07f, t), 9, 7);
            }
            w.Felt().Ball(new Vector3(0f, high - 0.35f, -0.3f), new Vector3(0.8f, 0.55f, 0.8f), 14, 9);
            w.Lamps().Ball(new Vector3(0f, high + 0.1f, -0.3f), Vector3.one * 0.5f, 16, 11);
            return w.Build("root of the Smother");
        }

        /// The knot that holds a world: a great ball of ropes, with light in its gaps. The heart is the same, and much bigger.
        public static Mesh Knot(int number, bool heart)
        {
            var w = new Works();
            var dice = new System.Random(number * 13 + 3);
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            // (One is about as wide as high; whoever draws it makes it as big as it should be.)
            w.Lamps().Ball(Vector3.up * 0.9f, Vector3.one * 0.74f, 20, 14);
            int many = heart ? 15 : 10;
            for (int i = 0; i < many; i++)
            {
                var axis = new Vector3(R(-1f, 1f), R(-0.6f, 0.6f), R(-1f, 1f)).normalized;
                var x = Vector3.Cross(axis, Vector3.up).normalized;
                var y = Vector3.Cross(axis, x);
                float wave = R(0f, 6f), r = R(0.8f, 0.94f), thick = R(0.13f, 0.22f);
                Rope(w, t => Vector3.up * 0.9f + (x * Mathf.Cos(t * 6.2832f) + y * Mathf.Sin(t * 6.2832f)) * (r + 0.05f * Mathf.Sin(t * 12.566f + wave)), t => thick * (0.85f + 0.3f * Mathf.Sin(t * 12.566f + wave)), 26, 8);
            }
            for (int i = 0; i < 9; i++)
            {
                float a = i * 0.698f + R(-0.2f, 0.2f), far = R(1.2f, 2.3f);
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Rope(w, t => d * (0.55f + far * t) + Vector3.up * (0.62f * Mathf.Cos(t * 1.7f) - 0.12f * t), t => Mathf.Lerp(0.24f, 0.04f, t), 10, 7);
            }
            return w.Build(heart ? "heart of the Smother" : "knot of the Smother");
        }
    }

    /// The great strands in space: from planet to planet, and out into the dark toward the next star.
    public class SmotherSights : MonoBehaviour
    {
        /// How far one is seen that goes on to another star.
        const float Away = 15000f;
        SpaceStageGame game;
        StarSystem system;
        int stamp = -1;
        class Line { public System.Func<float, Vector3> way; public System.Func<float, float> thick; public bool live, back; public float own; }
        readonly List<Line> lines = new List<Line>();
        readonly List<Object> made = new List<Object>();
        Transform all;
        public int Many => lines.Count;

        public static SmotherSights Make(SpaceStageGame g) { var s = new GameObject("Strands").AddComponent<SmotherSights>(); s.game = g; return s; }

        /// (Every moment one is in space.)
        public void Look()
        {
            if (system == game.system && stamp == game.smother.stamp) return;
            (system, stamp) = (game.system, game.smother.stamp);
            Clear();
            all = new GameObject("strands").transform;
            all.SetParent(system.transform, false);
            var star = system.star;
            foreach (var s in game.smother.Strands)
            {
                bool a = s.a / 8 == star.id, b = s.b / 8 == star.id;
                if (!a && !b) continue;
                bool live = game.smother.Of(s.a) is Hold h && h.linked;
                if (a && b) Between(star.planets[s.a % 8], star.planets[s.b % 8], live);
                else Out(star.planets[(a ? s.a : s.b) % 8], game.stars.all[(a ? s.b : s.a) / 8].at - star.at, live, b);
            }
        }

        void Between(PlanetPlan p, PlanetPlan q, bool live)
        {
            var d = q.at - p.at;
            float far = d.magnitude, own = (p.Key * 31 + q.Key) % 17;
            // (In a high bow, so that it never goes through the sun.)
            var bow = (Vector3.up * (own % 2f < 1f ? 1f : -1f) + Vector3.ProjectOnPlane((p.at + q.at) * 0.5f, d).normalized * 0.8f).normalized * Mathf.Min(far * 0.3f, 2600f);
            Vector3 a = p.at + (d.normalized + bow.normalized * 0.5f).normalized * p.radius * 0.9f, b = q.at + (-d.normalized + bow.normalized * 0.5f).normalized * q.radius * 0.9f, m = (a + b) * 0.5f + bow;
            float ra = p.radius * 0.055f, rb = q.radius * 0.055f, len = Mathf.Max(1f, far);
            Draw(t => Vector3.Lerp(Vector3.Lerp(a, m, t), Vector3.Lerp(m, b, t), t), t => Mathf.Lerp(ra, rb, t) * (1f + 2.4f * (Mathf.Exp(-t * len / (p.radius * 0.3f)) + Mathf.Exp(-(1f - t) * len / (q.radius * 0.3f)))), live, false, own, len);
        }

        void Out(PlanetPlan p, Vector3 to, bool live, bool back)
        {
            var d = to.normalized;
            float own = p.Key % 13;
            // (Not into another world or the sun.)
            for (int i = 0; i < 12; i++)
            {
                bool free = true;
                foreach (var y in system.bodies) { if (y.plan == p) continue; float along = Mathf.Clamp(Vector3.Dot(y.at - p.at, d), 0f, Away); free &= (p.at + d * along - y.at).magnitude > y.radius * 1.35f + 60f; }
                if (free) break;
                d = (to.normalized + Quaternion.AngleAxis(i * 137f, to.normalized) * Vector3.Cross(to, Vector3.up).normalized * 0.09f * (i + 1)).normalized;
            }
            var side = Vector3.Cross(d, Vector3.up).normalized;
            var up = Vector3.Cross(side, d);
            Vector3 a = p.at + d * p.radius * 0.9f;
            float r = p.radius * 0.055f;
            Draw(t => { float l = t * t * Away; return a + d * l + (side * Mathf.Sin(l * 0.0011f + own) + up * Mathf.Cos(l * 0.0008f + own) - up * Mathf.Cos(own) - side * Mathf.Sin(own)) * 150f * Mathf.Min(1f, l / 1500f); },
                t => r * Mathf.Lerp(1f, 0.55f, t) * (1f + 2.4f * Mathf.Exp(-t * t * Away / (p.radius * 0.3f))), live, back, own, Away);
        }

        void Draw(System.Func<float, Vector3> way, System.Func<float, float> thick, bool live, bool back, float own, float len)
        {
            var w = new Works();
            SmotherShapes.Strand(w, way, thick, 5, Mathf.Clamp(len / 1500f, 2f, 6f), 72, 9, own);
            var mesh = w.Build("strand");
            var m = SmotherShapes.Look(3, thick(0.5f) * 0.55f);
            if (!live) m.SetColor("_BaseColor", Color.gray);
            made.Add(mesh);
            made.Add(m);
            var t_ = new GameObject("strand").transform;
            t_.SetParent(all, false);
            t_.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t_.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            lines.Add(new Line { way = way, thick = thick, live = live, back = back, own = own });
        }

        /// Light runs along the strands that hang on the heart.
        public void Draw(Glow glow)
        {
            var ship = game.flight.at;
            // Its heart beats, and one sees it from far off.
            foreach (var p in system.star.planets)
            {
                if (!p.core && p.guard == 0) continue;
                float k = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(Time.time * 2.6f), 4f);
                glow.Orb(p.at - ship, p.radius * (2f + 0.25f * k), (p.core ? new Color(0.8f, 0.82f, 0.95f) : new Color(1f, 0.36f, 0.42f) * 0.6f) * (0.35f + 0.5f * k));
            }
            foreach (var l in lines)
            {
                if (!l.live) continue;
                for (int i = 0; i < 4; i++)
                {
                    float t = Mathf.Repeat(Time.time * 0.045f + i * 0.25f + l.own * 0.13f, 1f), k = Mathf.Sin(t * Mathf.PI);
                    if (l.back) t = 1f - t;
                    glow.Orb(l.way(t) - ship, l.thick(t) * 3.2f, new Color(0.8f, 0.82f, 0.95f) * (0.34f * k));
                }
            }
        }

        void Clear()
        {
            lines.Clear();
            if (all != null) CellAssets.Kill(all.gameObject);
            foreach (var o in made) if (o != null) CellAssets.Kill(o);
            made.Clear();
        }
        void OnDestroy() => Clear();
    }
}

using System.Collections.Generic;
using Spork.Cell;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;
using UnityEngine.Rendering;

namespace Spork.SpaceStage
{
    /// What things of the Smother are made of: ropes wound round one another, tufts with lamps on stalks, its roots, its knot and its heart.
    public static class SmotherShapes
    {
        /// Paint for a lamp of it (its shader lets it shine).
        static readonly Color Lamp = new Color(1f, 0.9f, 0.72f);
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
                if (!p.core) continue;
                float k = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(Time.time * 2.6f), 4f);
                glow.Orb(p.at - ship, p.radius * (2f + 0.25f * k), new Color(1f, 0.6f, 0.42f) * (0.35f + 0.5f * k));
            }
            foreach (var l in lines)
            {
                if (!l.live) continue;
                for (int i = 0; i < 4; i++)
                {
                    float t = Mathf.Repeat(Time.time * 0.045f + i * 0.25f + l.own * 0.13f, 1f), k = Mathf.Sin(t * Mathf.PI);
                    if (l.back) t = 1f - t;
                    glow.Orb(l.way(t) - ship, l.thick(t) * 3.2f, new Color(1f, 0.72f, 0.46f) * (0.34f * k));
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

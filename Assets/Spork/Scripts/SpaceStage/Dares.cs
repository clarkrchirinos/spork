using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.ModernWarStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// A challenge on a planet, from stepping into its tall light until it is won or lost.
    public abstract class Dare
    {
        public Dares.Sort sort;
        public Explore x;
        public System.Random dice;
        /// How long it goes on, and how long it may (0: as long as you like).
        public float clock, time;
        public bool won;
        /// Why it is lost (null: it isn't).
        public string lost;
        public Transform root;

        public abstract string Goal { get; }
        public abstract string Way { get; }
        /// Where the small arrow points.
        public virtual Vector3? Arrow => null;
        public virtual IEnumerable<ITarget> Targets => System.Array.Empty<ITarget>();
        public abstract void Begin();
        public abstract void Step(float dt);
        public virtual void Tidy(bool well) { if (root != null) CellAssets.Kill(root.gameObject); }

        public float Left => Mathf.Max(0f, time - clock);
        protected string Clock { get { int s = Mathf.CeilToInt(Left); return $"{s / 60}:{s % 60:00}"; } }
        public float R(float a, float b) => a + (float)dice.NextDouble() * (b - a);
        protected static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        protected Vector3 Light => x.light.Value;
        /// How fast you walk, meters in a second (for times that are fair to everybody).
        protected float Pace => Mathf.Max(0.8f, x.visit.player.MaxSpeed);
        protected Vector3 On(Vector3 p) { p.y = x.site.HeightAt(p.x, p.z); return p; }
        protected Transform Root => root != null ? root : root = NewRoot();
        Transform NewRoot() { var t = new GameObject(Dares.Name(sort)).transform; t.SetParent(x.transform, false); return t; }
        protected bool Near(Vector3 p, float room, float high = 3.5f) => Flat(p - x.Feet).magnitude < room + x.visit.player.Radius * 0.5f && Mathf.Abs(p.y - x.Feet.y) < high;
        protected void Sparkle(Vector3 at, Color c, int many = 18) { c.a = 0.95f; for (int i = 0; i < many; i++) x.look.puffs.Add(at, new Vector3(R(-2.6f, 2.6f), R(0.5f, 4f), R(-2.6f, 2.6f)), 0.9f, 0.16f, 0.03f, c, 5f, 1f); }
    }

    /// The ways over a planet's ground from one spot: how far everything is on foot.
    public class Paths
    {
        readonly int[] from;
        public readonly float[] far;
        public Paths(Landforms l, Vector3 start)
        {
            int n = Landforms.Cells * Landforms.Cells, side = Landforms.Cells;
            from = new int[n];
            far = new float[n];
            for (int i = 0; i < n; i++) (from[i], far[i]) = (-1, float.MaxValue);
            var todo = new Queue<int>();
            int s = Landforms.CellOf(start.x, start.z);
            far[s] = 0f;
            todo.Enqueue(s);
            while (todo.Count > 0)
            {
                int c = todo.Dequeue();
                for (int way = 0; way < 4; way++)
                {
                    if ((l.ways[c] & 1 << way) == 0) continue;
                    int to = c + (way == 0 ? 1 : way == 1 ? -1 : way == 2 ? side : -side);
                    if (far[to] < float.MaxValue) continue;
                    (far[to], from[to]) = (far[c] + Landforms.Cell, c);
                    todo.Enqueue(to);
                }
            }
        }
        public float To(Vector3 p) => far[Landforms.CellOf(p.x, p.z)];
        /// Step by step to there (empty: there is no way).
        public List<Vector3> Way(Vector3 to)
        {
            var all = new List<Vector3>();
            int c = Landforms.CellOf(to.x, to.z);
            if (far[c] == float.MaxValue) return all;
            for (; c >= 0; c = from[c]) { var m = Landforms.Middle(c); all.Add(new Vector3(m.x, 0f, m.y)); }
            all.Reverse();
            return all;
        }
    }

    public static class Dares
    {
        public enum Sort { Race, Shards, Little, Echo, Falling, Locked, Sleepers }
        public const int Many = 7;
        /// (For the checks: this one, everywhere.)
        public static Sort? only;

        public static string Name(Sort s) => s switch { Sort.Race => "Race of lights", Sort.Shards => "Sky shards", Sort.Little => "The lost little one", Sort.Echo => "Echo stones", Sort.Falling => "Falling stars", Sort.Locked => "Locked in stone", _ => "Stone sleepers" };
        public static int Pays(Sort s) => s switch { Sort.Race => 200, Sort.Shards => 200, Sort.Little => 250, Sort.Echo => 150, Sort.Falling => 200, Sort.Locked => 300, _ => 400 };

        /// Which challenge waits there: on three worlds in four, and at your own sun on every one but your moon.
        public static Sort? Of(PlanetPlan p)
        {
            if (p.home || p.star == 0 && p.moonOf >= 0 && p.life < 0.05f) return null;
            if (only != null) return only;
            var d = new System.Random(p.Key * 613 + (int)(p.seed.z * 331f) + 17);
            if (p.star != 0 && d.Next(4) == 0) return null;
            var s = (Sort)d.Next(Many);
            // (At your own sun each of them another one.)
            if (p.star == 0) s = (Sort)((p.index * 2 + 1) % Many);
            if (s == Sort.Little && !p.Bears) s = d.Next(2) == 0 ? Sort.Locked : Sort.Shards;
            return s;
        }

        public static Dare Make(Sort s, Explore x)
        {
            Dare d = s switch { Sort.Race => new Race(), Sort.Shards => new Shards(), Sort.Little => new Little(), Sort.Echo => new Echo(), Sort.Falling => new Falling(), Sort.Locked => new Locked(), _ => new Sleepers() };
            (d.sort, d.x, d.dice) = (s, x, new System.Random(x.plan.Key * 97 + (int)s));
            return d;
        }

        public static Mesh Shard => MeshKit.CachedMesh("sky shard", () =>
        {
            var w = new Works().Of(Craft.Kind.Crystal, new Color(0.45f, 0.85f, 1f), true);
            w.Rod(Vector3.zero, Vector3.up * 0.55f, 0.24f, 0.01f, 6);
            w.Rod(Vector3.zero, Vector3.down * 0.4f, 0.24f, 0.01f, 6);
            return w.Build("sky shard");
        });
        /// A lump of rock, not quite round. eyes: two lamps look out of it. lit: something shines through its cracks.
        public static Mesh Lump(int n, Color stone, bool eyes, Color lit) => MeshKit.CachedMesh($"lump {n} {ColorUtility.ToHtmlStringRGB(stone)} {eyes} {ColorUtility.ToHtmlStringRGB(lit)}", () =>
        {
            var w = new Works();
            var d = new System.Random(n * 7 + 3);
            w.Of(Craft.Kind.Stone, stone);
            Vector3 q = new Vector3((float)d.NextDouble() * 9f, (float)d.NextDouble() * 9f, 3f);
            w.Skin(26, 40, (v, u) =>
            {
                float a = u * 2f * Mathf.PI, b = v * Mathf.PI;
                var o = new Vector3(Mathf.Sin(b) * Mathf.Cos(a), Mathf.Cos(b), Mathf.Sin(b) * Mathf.Sin(a));
                // (The seam meets, as it only asks where on the ball it is.)
                float r = 0.86f + 0.24f * Mathf.PerlinNoise(o.x * 1.6f + o.y * 0.7f + q.x + 5f, o.z * 1.6f - o.y * 0.9f + q.y + 5f) + 0.09f * Mathf.PerlinNoise(o.x * 4.3f + o.y * 3f + q.y + 9f, o.z * 4.3f + q.x + 9f);
                return o * r;
            }, u => Vector3.zero);
            w.Of(Craft.Kind.Crystal, lit, true);
            if (eyes) foreach (float s in new[] { -1f, 1f }) w.Ball(new Vector3(s * 0.34f, 0.28f, 0.88f), Vector3.one * 0.15f, 14, 9);
            for (int i = 0; i < (eyes ? 9 : 16); i++) { var o = new Vector3((float)d.NextDouble() - 0.5f, (float)d.NextDouble() - 0.35f, (float)d.NextDouble() - 0.5f).normalized; w.Rod(o * 0.8f, o * 1.16f, 0.07f, 0.015f, 6); }
            return w.Build("lump");
        });
    }

    // ---------- The seven ----------

    /// Through a row of rings before the time is up.
    public class Race : Dare
    {
        public readonly List<(Vector3 at, Vector3 way)> rings = new List<(Vector3, Vector3)>();
        public int next;
        public override string Goal => $"Through the rings: {next} of {rings.Count}";
        public override string Way => Clock;
        public override Vector3? Arrow => next < rings.Count ? rings[next].at + Vector3.up * 3.6f : (Vector3?)null;
        const float Apart = 21f;

        public override void Begin()
        {
            // Somewhere a good run away, by the way one can really go.
            var paths = new Paths(x.site.land, Light);
            Vector3 best = Light;
            float most = 0f, want = 185f;
            for (int i = 0; i < 40; i++) if (Explore.Spot(x.site, dice, 25f, 220f, 0.8f) is Vector3 p && paths.To(p) < float.MaxValue) { float fit = -Mathf.Abs(paths.To(p) - want); if (most == 0f || fit > most) (most, best) = (fit, p); }
            var way = paths.Way(best);
            float gone = 0f;
            for (int i = 1; i < way.Count; i++)
            {
                gone += (way[i] - way[i - 1]).magnitude;
                if (gone < Apart && i < way.Count - 1) continue;
                gone = 0f;
                var a = way[Mathf.Max(0, i - 3)];
                rings.Add((On(way[i]), Flat(way[Mathf.Min(way.Count - 1, i + 3)] - a).normalized));
            }
            float far = (way.Count - 1) * Landforms.Cell;
            time = Mathf.Ceil(far / Pace * 1.08f + 6f);
        }
        public override void Step(float dt)
        {
            for (int i = next; i < Mathf.Min(rings.Count, next + 4); i++)
            {
                var (at, way) = rings[i];
                var c = i == next ? new Color(1f, 0.74f, 0.24f) * 1.5f : new Color(0.35f, 0.7f, 1f) * (0.75f - 0.18f * (i - next));
                float r = 2.5f + (i == next ? 0.12f * Mathf.Sin(clock * 5f) : 0f);
                x.glow.Ring(at + Vector3.up * 2f, way, r, i == next ? 0.24f : 0.13f, c);
                if (i == next) { x.glow.Patch(x.site, at, 2.6f, c * 0.5f); x.glow.Pillar(at, 30f, 0.8f, c * 0.35f); }
            }
            if (next < rings.Count && Near(rings[next].at, 2.7f, 5f)) { Sparkle(rings[next].at + Vector3.up * 2f, new Color(1f, 0.85f, 0.45f)); next++; }
            won = next >= rings.Count;
        }
    }

    /// Splinters of light that fell from the sky: all of them, the last ones in high places.
    public class Shards : Dare
    {
        public readonly List<(Vector3 at, Transform t)> left = new List<(Vector3, Transform)>();
        public int all;
        public override string Goal => $"Gather the sky shards: {all - left.Count} of {all}";
        public override string Way => Clock;
        public override Vector3? Arrow => left.Count == 0 ? (Vector3?)null : left.OrderBy(s => (s.at - x.Feet).sqrMagnitude).First().at + Vector3.up * 2.6f;
        public override void Begin()
        {
            var paths = new Paths(x.site.land, Light);
            var spots = new List<Vector3>();
            for (int i = 0; i < 6; i++)
            {
                Vector3? best = null;
                for (int k = 0; k < (i < 3 ? 1 : 9); k++)
                    if (Explore.Spot(x.site, dice, 12f, i < 3 ? 48f : 95f, 0.8f, Light) is Vector3 p && paths.To(p) < 260f && !spots.Exists(o => (o - p).magnitude < 11f) && (best == null || p.y > best.Value.y)) best = p;
                if (best != null) spots.Add(best.Value);
            }
            if (spots.Count == 0) spots.Add(Light + Vector3.right * 0.1f);
            foreach (var p in spots) { var t = x.Thing("shard", Dares.Shard, Root); t.position = p + Vector3.up * 1.2f; left.Add((p, t)); }
            all = left.Count;
            // (How long it takes if one always goes to the nearest.)
            float far = 0f;
            var rest = new List<Vector3>(spots);
            var at = Light;
            while (rest.Count > 0)
            {
                var from = new Paths(x.site.land, at);
                var n = rest.OrderBy(from.To).First();
                far += Mathf.Min(300f, from.To(n));
                rest.Remove(n);
                at = n;
            }
            time = Mathf.Ceil(far / Pace * 1.35f + 20f);
        }
        public override void Step(float dt)
        {
            var c = new Color(0.4f, 0.82f, 1f);
            for (int i = left.Count - 1; i >= 0; i--)
            {
                var (at, t) = left[i];
                t.SetPositionAndRotation(at + Vector3.up * (1.25f + 0.15f * Mathf.Sin(clock * 2f + i)), Quaternion.Euler(0f, clock * 80f + i * 60f, 0f));
                x.glow.Orb(t.position, 1.5f, c * 0.5f);
                x.glow.Pillar(at, 34f, 0.7f, c * 0.55f, i);
                x.glow.Star(t.position, 0.8f + 0.2f * Mathf.Sin(clock * 3f + i), c);
                if (!Near(at, 1.7f)) continue;
                Sparkle(t.position, new Color(0.6f, 0.92f, 1f));
                CellAssets.Kill(t.gameObject);
                left.RemoveAt(i);
            }
            won = left.Count == 0;
        }
    }

    /// A small one has lost its mother. It runs after you while it can see you.
    public class Little : Dare
    {
        public Beast little, mother;
        public bool found, home;
        float away;
        const float Sees = 24f;
        /// Your own steps: it comes the same way, so that it gets by wherever you did.
        readonly List<Vector3> steps = new List<Vector3>();
        /// How long it has not come any farther, though it wants to.
        float waits;
        Vector3? Next()
        {
            if (!found || away > Sees || away < 2.4f) return null;
            // (Whichever of them it has come near to: on from there. So it never runs in circles round one it missed.)
            for (int i = Mathf.Min(steps.Count - 2, 12); i >= 0; i--) if (Flat(steps[i] - little.At).magnitude < 1.7f) { steps.RemoveRange(0, i + 1); waits = 0f; break; }
            return steps.Count > 0 ? steps[0] + Flat(steps[0] - little.At).normalized * 5f : x.Feet;
        }
        public override string Goal => found ? "Lead the little one to its mother" : "Find the lost little one";
        public override string Way => (found && away > Sees ? "It can't see you any more. Go back to it.   " : found ? "Don't run too far ahead.   " : "") + Clock;
        public override Vector3? Arrow => !found || away > Sees ? little.At + Vector3.up * (little.high + 1.2f) : mother.At + Vector3.up * (mother.high + 1.5f);

        public override void Begin()
        {
            var kind = x.beasts.kinds.Where(k => !k.fierce && k.way != BeastKind.Way.Floats).OrderByDescending(k => k.size).First();
            var paths = new Paths(x.site.land, Light);
            mother = x.beasts.all.Where(b => b.kind == kind && b.There && paths.To(b.home) < 400f).OrderByDescending(b => b.size).FirstOrDefault();
            if (mother == null || mother.size < 1.6f) mother = x.beasts.Add(kind, Mathf.Max(3f, kind.size), Explore.Spot(x.site, dice, 14f, 70f, 2.5f, Light) ?? Light + Vector3.forward * 6f);
            if (paths.To(mother.At) > 400f) { mother.At = On(Explore.Spot(x.site, dice, 14f, 70f, 2.5f, Light) ?? Light + Vector3.forward * 6f); mother.home = mother.At; }
            mother.Wait();
            // (Where one gets to from the light, and from there to the mother.)
            Vector3 at = Light;
            float far = 0f;
            for (int i = 0; i < 60; i++)
            {
                if (!(Explore.Spot(x.site, dice, 30f, 80f + i, 1f, mother.At) is Vector3 p) || paths.To(p) > 230f) continue;
                float then = new Paths(x.site.land, p).To(mother.At);
                if (then > 260f) continue;
                (at, far) = (p, paths.To(p) + then);
                break;
            }
            little = x.beasts.Add(kind, Mathf.Clamp(mother.size * 0.26f, 0.42f, 1.2f), at);
            little.follows = () => home ? mother.At - mother.T.right * (mother.radius + 1f) : Next();
            little.speed = Pace * 1.25f;
            time = Mathf.Ceil(far / Pace * 1.5f + 45f);
        }
        public override void Step(float dt)
        {
            away = Flat(little.At - x.Feet).magnitude;
            var c = new Color(1f, 0.62f, 0.75f);
            if (!found) { x.glow.Pillar(little.At, 26f, 0.9f, c * 0.7f); x.glow.Patch(x.site, little.At, 1.6f, c * 0.7f); }
            else x.glow.Patch(x.site, mother.At, mother.radius + 4f, new Color(0.5f, 1f, 0.7f) * 0.6f);
            if (found && (steps.Count == 0 || Flat(steps[steps.Count - 1] - x.Feet).magnitude > 1f)) steps.Add(x.Feet);
            waits = found && away > 3.5f && away < Sees && steps.Count > 1 ? waits + dt : 0f;
            // Something is in its way: it hops to where you went.
            if (waits > 2f) { waits = 0f; little.At = On(steps[0]); steps.RemoveAt(0); little.body.bounce = 1f; }
            if (!found && away < 4.5f) { found = true; little.body.bounce = 1f; Sparkle(little.Middle, new Color(1f, 0.75f, 0.85f)); }
            if (!found || Flat(little.At - mother.At).magnitude > mother.radius + 5.5f) return;
            home = won = true;
            Sparkle(mother.Middle, new Color(1f, 0.75f, 0.85f), 30);
        }
        public override void Tidy(bool well)
        {
            base.Tidy(well);
            mother.follows = null;
            mother.Forget();
            if (!well) { x.beasts.all.Remove(little); CellAssets.Kill(little.T.gameObject); }
        }
    }

    /// Stones that light up one after the other: step on them in the same order. Three rounds, each one longer.
    public class Echo : Dare
    {
        public const int Stones = 5, Rounds = 3;
        public readonly Vector3[] at = new Vector3[Stones];
        public readonly List<int> tune = new List<int>();
        public int round, step;
        public bool showing = true;
        float beat = -1.2f;
        int under = -1;
        readonly float[] lit = new float[Stones];
        static readonly Color[] Lights = { new Color(1f, 0.4f, 0.36f), new Color(1f, 0.78f, 0.25f), new Color(0.36f, 1f, 0.55f), new Color(0.36f, 0.72f, 1f), new Color(0.85f, 0.45f, 1f) };
        const float Each = 0.75f;
        public override string Goal => showing ? "Watch the stones" : $"Your turn: {step} of {tune.Count}";
        public override string Way => showing ? $"Round {round + 1} of {Rounds}" : "Step on them in the same order.   " + Clock;
        public override void Begin()
        {
            for (int i = 0; i < Stones; i++)
            {
                float a = i * 2f * Mathf.PI / Stones + 0.4f;
                // (As far out as the ground is even.)
                for (float r = 6.5f; r > 3.4f; r -= 0.4f) { at[i] = On(Light + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r); if (Mathf.Abs(at[i].y - Light.y) < r * 0.3f && x.site.land.Normal(at[i].x, at[i].z, 1.4f).y > 0.9f && x.site.land.reached[Landforms.CellOf(at[i].x, at[i].z)]) break; }
                var c = Lights[i];
                var t = x.Thing("echo stone", MeshKit.CachedMesh("echo stone " + i, () =>
                {
                    var w = new Works().Of(Craft.Kind.Stone, new Color(0.62f, 0.6f, 0.66f));
                    w.Round(Vector3.down * 0.9f, 40, (0f, 1.5f), (0.95f, 1.42f), (1.08f, 1.28f), (1.1f, 0.7f));
                    w.Of(Craft.Kind.Crystal, c, true);
                    w.Round(Vector3.up * 0.15f, 30, (0f, 0.75f), (0.09f, 0.68f), (0.12f, 0.3f));
                    return w.Build("echo stone");
                }), Root);
                t.SetPositionAndRotation(at[i], Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, x.site.land.Normal(at[i].x, at[i].z, 1.4f), 0.45f)));
            }
            Tune();
        }
        void Tune()
        {
            tune.Clear();
            for (int i = 0; i < 3 + round; i++) { int n; do n = dice.Next(Stones); while (i > 0 && n == tune[i - 1]); tune.Add(n); }
            (showing, beat, step) = (true, -1.2f, 0);
        }
        public override void Step(float dt)
        {
            if (showing)
            {
                time = 0f;
                int was = Mathf.FloorToInt(beat / Each);
                beat += dt;
                int now = Mathf.FloorToInt(beat / Each);
                if (now != was && now >= 0 && now < tune.Count) lit[tune[now]] = 1f;
                if (now > tune.Count) (showing, time) = (false, clock + 14f + tune.Count * 5f);
            }
            int on = -1;
            for (int i = 0; i < Stones; i++)
            {
                lit[i] = Mathf.Max(0f, lit[i] - dt * 1.7f);
                float k = 0.16f + lit[i];
                x.glow.Pillar(at[i], 3f + 11f * lit[i], 1.1f, Lights[i] * k * 1.3f, i);
                x.glow.Patch(x.site, at[i], 1.9f + lit[i], Lights[i] * k);
                if (lit[i] > 0.05f) x.glow.Orb(at[i] + Vector3.up * 0.5f, 2.2f * lit[i], Lights[i] * lit[i] * 1.5f);
                if (Near(at[i], 1.2f)) on = i;
            }
            if (on == under) return;
            under = on;
            if (on < 0 || showing) return;
            lit[on] = 1f;
            if (tune[step] != on) { lost = "That was another stone."; return; }
            Sparkle(at[on] + Vector3.up * 0.4f, Lights[on], 10);
            if (++step < tune.Count) return;
            if (++round >= Rounds) won = true; else Tune();
        }
    }

    /// Stars come down one by one: be there when they land.
    public class Falling : Dare
    {
        public const int All = 10, Wanted = 6;
        const float High = 95f, Room = 3.1f;
        public Vector3 at;
        public float left, takes;
        public int fallen, caught;
        Vector3 from;
        Paths paths;
        public override string Goal => $"Catch falling stars: {caught} of {Wanted}";
        public override string Way => fallen >= All ? "" : $"Stand where they come down.   {All - fallen} to come";
        public override Vector3? Arrow => at + Vector3.up * 2.4f;
        public override void Begin() => Next();
        void Next()
        {
            var you = x.Feet;
            paths = new Paths(x.site.land, you);
            at = On(you);
            for (int i = 0; i < 30; i++) if (Explore.Spot(x.site, dice, 7f, 19f, 0.5f, you) is Vector3 p && paths.To(p) < 30f && Flat(p - Light).magnitude < 75f) { at = p; break; }
            left = takes = Mathf.Min(30f, paths.To(at)) / Pace * 1.12f + 1.7f;
            from = new Vector3(R(-0.5f, 0.5f), 1f, R(-0.5f, 0.5f)).normalized;
        }
        public override void Step(float dt)
        {
            left -= dt;
            float k = Mathf.Clamp01(1f - left / takes);
            var c = new Color(1f, 0.82f, 0.42f);
            var star = at + from * High * (1f - k * k);
            x.glow.Star(star, 4.6f, c * 1.8f);
            x.glow.Orb(star, 2.4f, c * 1.6f);
            x.glow.Beam(star + from * 26f, star, 1.1f, Color.clear, c * 1.4f);
            x.glow.Pillar(at, 24f, 0.5f, c * 0.5f * k);
            x.glow.Patch(x.site, at, Room, c * (0.55f + 0.45f * k));
            x.glow.Ring(at + Vector3.up * 0.25f, Vector3.up, Room + 7f * (1f - k), 0.12f, c * k);
            if (left > 0f) return;
            fallen++;
            bool there = Near(at, Room);
            if (there) { caught++; Sparkle(at + Vector3.up, new Color(1f, 0.9f, 0.6f), 26); }
            else x.look.puffs.Burst(at, 1.2f, 16, 4f, 1f, 1f, x.Dust(at, 0.5f));
            if (caught >= Wanted) { won = true; return; }
            if (caught + All - fallen < Wanted) { lost = "Too many fell to the ground."; return; }
            Next();
        }
    }

    /// Lumps of rock with something shining in them: only sunlight opens them.
    public class Locked : Dare
    {
        public class Lump : ITarget
        {
            public Locked of;
            public Vector3 at;
            public float size, hard = Hard;
            public Transform t;
            public const float Hard = 3.4f;
            public Vector3 Middle => at + Vector3.up * size * 0.6f;
            public float Round => size;
            public bool There => hard > 0f;
            public void Hit(float power, Vector3 from, Weapon with) { if (with == Weapon.Lance) hard -= power; else of.wrong = 2.5f; }
            public bool Catch(float secs) { of.wrong = 2.5f; return false; }
            public void Push(Vector3 by) { }
        }
        public readonly List<Lump> lumps = new List<Lump>();
        public float wrong;
        int Open => lumps.Count(l => !l.There);
        public override string Goal => $"Cut the stones open: {Open} of {lumps.Count}";
        public override string Way => (wrong > 0f ? "Only the sun lance (1) can do that.   " : "Hold the sun lance on them.   ") + Clock;
        public override IEnumerable<ITarget> Targets => lumps;
        public override Vector3? Arrow => lumps.Where(l => l.There).OrderBy(l => (l.at - x.Feet).sqrMagnitude).Select(l => (Vector3?)(l.at + Vector3.up * (l.size * 1.7f + 0.9f))).FirstOrDefault();
        public override void Begin()
        {
            var paths = new Paths(x.site.land, Light);
            float far = 0f;
            for (int i = 0; i < 5; i++)
                if (Explore.Spot(x.site, dice, 9f, 26f + i * 7f, 2f, Light) is Vector3 p && paths.To(p) < 160f && !lumps.Exists(l => (l.at - p).magnitude < 7f))
                {
                    var l = new Lump { of = this, at = p, size = R(1.1f, 1.7f), t = x.Thing("lump", Dares.Lump(i, x.Stone, false, new Color(1f, 0.72f, 0.3f)), Root) };
                    l.t.SetPositionAndRotation(l.Middle, Quaternion.Euler(0f, R(0f, 360f), 0f));
                    l.t.localScale = Vector3.one * l.size;
                    lumps.Add(l);
                    far += paths.To(p) * 0.8f;
                }
            if (lumps.Count == 0) { var p = On(Light + Vector3.forward * 5f); var l = new Lump { of = this, at = p, size = 1.3f, t = x.Thing("lump", Dares.Lump(0, x.Stone, false, new Color(1f, 0.72f, 0.3f)), Root) }; l.t.position = l.Middle; l.t.localScale = Vector3.one * l.size; lumps.Add(l); far = 5f; }
            time = Mathf.Ceil(far / Pace + lumps.Count * 6f + 14f);
            if (!x.arms.drawn || x.arms.now != Weapon.Lance) x.arms.Take(Weapon.Lance);
        }
        public override void Step(float dt)
        {
            wrong -= dt;
            var c = new Color(1f, 0.66f, 0.24f);
            foreach (var l in lumps)
            {
                if (l.t == null) continue;
                float hot = 1f - Mathf.Clamp01(l.hard / Lump.Hard);
                x.glow.Orb(l.Middle, l.size * (1.9f + hot * 1.4f), c * (0.18f + hot * 1.1f));
                l.t.position = l.Middle + new Vector3(Mathf.Sin(clock * 61f), 0f, Mathf.Sin(clock * 53f)) * 0.03f * hot;
                if (l.There) continue;
                // It bursts, and light flies out of it.
                x.sparks.Chips(l.Middle, Vector3.up, 40, Color.Lerp(x.plan.low, x.plan.mid, 0.5f), 5.5f, true);
                x.look.puffs.Burst(l.at, l.size, 16, 4f, 1f, 1.1f, x.Dust(l.at, 0.5f));
                Sparkle(l.Middle, new Color(1f, 0.85f, 0.45f), 26);
                CellAssets.Kill(l.t.gameObject);
                l.t = null;
            }
            won = Open == lumps.Count;
        }
    }

    /// Lumps of the ground that wake up and roll at you.
    public class Sleepers : Dare
    {
        public class Stone : ITarget
        {
            public Sleepers of;
            public Vector3 at, way, push;
            public float size, hard, wakes, held, high, vy, stun;
            public Quaternion turn = Quaternion.identity;
            public Transform t;
            public bool gone;
            public Vector3 Middle => at + Vector3.up * (size + high);
            public float Round => size;
            public bool There => !gone;
            public bool Awake => wakes <= 0f;
            public void Hit(float power, Vector3 from, Weapon with) { hard -= power; wakes = Mathf.Min(wakes, 0f); }
            public bool Catch(float secs) { if (held > 0f) return false; (held, vy) = (secs, 0f); wakes = 0f; return true; }
            public void Push(Vector3 by) { push += by * 0.9f; stun = 0.8f; }
        }
        public readonly List<Stone> stones = new List<Stone>();
        public const int All = 7;
        int Beaten => stones.Count(s => s.gone);
        public override string Goal => $"Beat the stone sleepers: {Beaten} of {stones.Count}";
        public override string Way => Flat(x.Feet - Light).magnitude > 55f ? "Don't run away from the light!" : "They wake up one after the other.";
        public override IEnumerable<ITarget> Targets => stones;
        public override Vector3? Arrow => stones.Where(s => !s.gone).OrderBy(s => s.Awake ? 0 : 1).ThenBy(s => (s.at - x.Feet).sqrMagnitude).Select(s => (Vector3?)(s.Middle + Vector3.up * (s.size + 1f))).FirstOrDefault();
        public override void Begin()
        {
            for (int i = 0; i < All; i++)
            {
                var p = Explore.Spot(x.site, dice, 11f, 27f, 1.4f, Light) ?? On(Light + Quaternion.Euler(0f, i * 51f, 0f) * Vector3.forward * 12f);
                var s = new Stone { of = this, at = p, size = i == All - 1 ? 1.75f : R(0.8f, 1.15f), wakes = 1.5f + i * 2.6f, t = x.Thing("sleeper", Dares.Lump(20 + i % 3, x.Stone, true, new Color(1f, 0.4f, 0.25f)), Root) };
                s.hard = s.size * 2f;
                s.turn = Quaternion.Euler(80f, R(0f, 360f), 0f);
                stones.Add(s);
            }
            if (!x.arms.drawn) x.arms.Take(x.arms.now);
        }
        public override void Step(float dt)
        {
            var player = x.visit.player;
            foreach (var s in stones)
            {
                if (s.gone) continue;
                s.wakes -= dt;
                s.stun -= dt;
                var to = Flat(x.Feet - s.at);
                if (s.held > 0f)
                {
                    s.held -= dt;
                    s.high = Mathf.Lerp(s.high, 2.4f, 1f - Mathf.Exp(-2f * dt));
                    s.turn = Quaternion.Euler(30f * dt, 50f * dt, 0f) * s.turn;
                    if (s.held <= 0f) s.vy = 0f;
                }
                else if (s.high > 0f)
                {
                    s.vy -= 15f * dt;
                    s.high += s.vy * dt;
                    if (s.high <= 0f) { s.high = 0f; s.hard -= 1.6f; x.look.puffs.Burst(s.at, s.size, 14, 5f, 0.9f, 0.9f, x.Dust(s.at, 0.5f)); }
                }
                else if (s.Awake)
                {
                    s.way = Vector3.Lerp(s.way, s.stun > 0f ? Vector3.zero : to.normalized * Mathf.Min(Pace * 0.86f, 4.4f), 1f - Mathf.Exp(-1.7f * dt));
                    s.push = Vector3.Lerp(s.push, Vector3.zero, 1f - Mathf.Exp(-2.6f * dt));
                    foreach (var o in stones) if (o != s && !o.gone) { var d = Flat(s.at - o.at); float room = s.size + o.size; if (d.magnitude < room && d.sqrMagnitude > 1e-4f) s.push += d.normalized * (room - d.magnitude) * 6f * dt; }
                    var was = s.at;
                    s.at = On(x.site.Move(s.at, s.at + (s.way + s.push) * dt, s.size * 0.5f, false));
                    var by = Flat(s.at - was);
                    if (by.sqrMagnitude > 1e-7f) s.turn = Quaternion.AngleAxis(by.magnitude / s.size * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, by)) * s.turn;
                    if (dice.NextDouble() < dt * 9f && by.sqrMagnitude > 1e-6f) x.look.puffs.Add(s.at, Vector3.up * 0.6f, 0.8f, 0.4f, 1.1f, x.Dust(s.at, 0.35f));
                    if (s.stun <= 0f && to.magnitude < s.size + player.Radius + 0.15f && Mathf.Abs(x.Feet.y - s.at.y) < s.size * 1.7f && x.CanAct)
                    {
                        x.beasts.bitten(0.07f + 0.05f * s.size, s.at);
                        s.push = -to.normalized * 9f;
                        s.stun = 1.1f;
                    }
                }
                // (Asleep it lies half in the ground.)
                float sunk = s.Awake ? 0f : Mathf.Clamp01(s.wakes) * s.size * 0.75f;
                s.t.SetPositionAndRotation(s.Middle + Vector3.down * sunk, s.turn);
                s.t.localScale = Vector3.one * s.size;
                if (s.Awake) x.glow.Orb(s.Middle, s.size * 1.7f, new Color(1f, 0.36f, 0.16f) * (0.16f + 0.5f * Mathf.Clamp01(s.stun)));
                if (s.hard > 0f) continue;
                s.gone = true;
                x.sparks.Chips(s.Middle, Vector3.up, 36, Color.Lerp(x.plan.low, x.plan.mid, 0.6f), 5f, true);
                x.look.puffs.Burst(s.at, s.size, 18, 5f, 1.1f, 1.3f, x.Dust(s.at, 0.55f));
                CellAssets.Kill(s.t.gameObject);
            }
            won = Beaten == stones.Count;
            if (!won && Flat(x.Feet - Light).magnitude > 75f) lost = "You ran away from them.";
        }
    }
}

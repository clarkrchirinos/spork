using System.Collections.Generic;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// Finds a way on foot across the island: round cliffs, deep water, rocks, trees and walls, and over bridges. The
    /// island is a grid of 3 m squares, with the same climbing and wading rules as Island.Whole. Only ground that can be
    /// reached from home and left again is used, so nobody walks down a cliff and can't get back.
    public class WayFinder
    {
        /// A straight wall or bridge, from a to b.
        public struct Strip
        {
            public Vector3 a, b;
            public float width;
        }

        public const float Grid = 3f;
        /// How steep a way may be (a little under what a creature can climb), and how much room it leaves beside things.
        public const float MaxSlope = Island.MaxClimb * 0.9f, Clearance = 0.45f;
        /// What makes a way longer than it is: each metre down a cliff counts as this many more, and wading as this many times.
        const float DropCost = 8f, WadeCost = 1.6f;
        const float Half = Grid * 0.5f;
        /// Slopes steeper than this share of the limit are looked at closely, in steps this long.
        const float CloserAt = 0.3f, Fine = 0.5f;

        /// The walls and bridges standing now. After changing them, call Changed.
        public readonly List<Strip> walls = new List<Strip>(), bridges = new List<Strip>();

        /// How high the walls are, for shots.
        public float wallHigh = VillageWall.High;

        readonly Island island;
        readonly Vector3 home;
        readonly int n, hn;
        /// Every half square: the height of the ground (or the bridge) there, and can one stand there?
        readonly float[] high;
        readonly bool[] open;
        /// Every square: which of its 8 neighbours one can walk to, and which of those mean going down a cliff.
        readonly byte[] ways, drops;
        /// Can it be reached from home, and can home be reached from it?
        readonly bool[] fromHome, toHome;

        // The search's own notes, used again each time (a square's notes count only if its stamp is this search's).
        readonly float[] cost;
        readonly int[] cameFrom, stamp, done;
        int search;
        readonly List<(float f, int k)> heap = new List<(float, int)>();
        readonly List<int> trail = new List<int>();
        readonly List<Vector3> rough = new List<Vector3>();

        static readonly int[] DI = { 1, -1, 0, 0, 1, 1, -1, -1 }, DJ = { 0, 0, 1, -1, 1, -1, 1, -1 };
        /// The direction back.
        static readonly int[] Back = { 1, 0, 3, 2, 7, 6, 5, 4 };

        public WayFinder(Island island, Vector3 home)
        {
            this.island = island;
            this.home = home;
            n = Mathf.CeilToInt(Island.Extent * 2f / Grid);
            hn = n * 2;
            high = new float[hn * hn];
            open = new bool[hn * hn];
            ways = new byte[n * n];
            drops = new byte[n * n];
            fromHome = new bool[n * n];
            toHome = new bool[n * n];
            cost = new float[n * n];
            cameFrom = new int[n * n];
            stamp = new int[n * n];
            done = new int[n * n];
            Look(0, hn - 1, 0, hn - 1);
        }

        /// A wall or a bridge was built or broken here.
        public void Changed(Vector3 at, float radius)
        {
            MeasureWalls();
            int Clamp(float v) => Mathf.Clamp(Mathf.RoundToInt((v + Island.Extent) / Half), 0, hn - 1);
            float r = radius + Grid;
            Look(Clamp(at.x - r), Clamp(at.x + r), Clamp(at.z - r), Clamp(at.z + r));
        }

        /// How near to home the nearest wall is and how far off the furthest: walls are mostly a ring, so nearly everywhere one
        /// look at the distance is enough to know that there is none.
        float wallNear = float.MaxValue, wallFar;

        void MeasureWalls()
        {
            wallNear = float.MaxValue;
            wallFar = 0f;
            foreach (var w in walls)
            {
                float room = w.width * 0.5f + Clearance;
                wallNear = Mathf.Min(wallNear, ToStrip(w, home.x, home.z, out _) - room);
                foreach (var e in new[] { w.a, w.b }) wallFar = Mathf.Max(wallFar, new Vector2(e.x - home.x, e.z - home.z).magnitude + room);
            }
        }

        public bool InWall(float x, float z) => InWall(x, z, Clearance);
        /// Is this in a wall, or nearer to one than room?
        public bool InWall(float x, float z, float room)
        {
            if (walls.Count == 0) return false;
            float d = (x - home.x) * (x - home.x) + (z - home.z) * (z - home.z);
            if (wallNear > 0f && d < wallNear * wallNear || d > wallFar * wallFar) return false;
            foreach (var w in walls) if (ToStrip(w, x, z, out _) < w.width * 0.5f + room) return true;
            return false;
        }

        /// Looks at the ground again in part of the grid (counted in half squares).
        void Look(int i0, int i1, int j0, int j1)
        {
            // Rows side by side on the computer's cores: each only writes its own squares. (The first question makes the island's
            // list of trunks and rocks, which must not happen on several cores at once.)
            Hits(home);
            System.Threading.Tasks.Parallel.For(i0, i1 + 1, i =>
            {
                for (int j = j0; j <= j1; j++)
                {
                    float x = -Island.Extent + i * Half, z = -Island.Extent + j * Half;
                    int k = i * hn + j;
                    // Far out at sea nothing matters.
                    if (Island.Out(x, z) > 1.15f) { high[k] = -9f; open[k] = false; continue; }
                    high[k] = GroundY(x, z);
                    open[k] = Stands(new Vector3(x, high[k], z));
                }
            });
            System.Threading.Tasks.Parallel.For(Mathf.Max(0, i0 / 2 - 1), Mathf.Min(n - 1, i1 / 2 + 1) + 1, i =>
            {
                for (int j = Mathf.Max(0, j0 / 2 - 1); j <= Mathf.Min(n - 1, j1 / 2 + 1); j++) Connect(i, j);
            });
            int start = NearestSquare(home, 12f, k => open[Middle(k)]);
            System.Array.Clear(fromHome, 0, fromHome.Length);
            System.Array.Clear(toHome, 0, toHome.Length);
            if (start < 0) return;
            Flood(start, fromHome, false);
            Flood(start, toHome, true);
        }

        /// The half square in the middle of a square.
        int Middle(int k) => k / n * 2 * hn + k % n * 2;

        void Connect(int i, int j)
        {
            int k = i * n + j, a = i * 2 * hn + j * 2;
            ways[k] = drops[k] = 0;
            if (!open[a]) return;
            for (int d = 0; d < 8; d++)
            {
                int bi = i + DI[d], bj = j + DJ[d];
                if (bi < 0 || bj < 0 || bi >= n || bj >= n) continue;
                int b = bi * 2 * hn + bj * 2, mid = (i * 2 + DI[d]) * hn + j * 2 + DJ[d];
                if (!open[b] || !open[mid]) continue;
                // Halfway too: a cliff is thinner than a step of this grid.
                float limit = MaxSlope * Half * (d < 4 ? 1f : 1.4142f);
                float first = high[mid] - high[a], second = high[b] - high[mid];
                if (Mathf.Max(first, second) > limit) continue;
                if (walls.Count > 0 && CrossesWall(Place(k), Place(bi * n + bj))) continue;
                // Trunks and small rocks can stand between the points too.
                if (Hits(Vector3.Lerp(Place(k), Place(bi * n + bj), 0.25f)) || Hits(Vector3.Lerp(Place(k), Place(bi * n + bj), 0.75f))) continue;
                // On a slope, look closer: a short steep bit can hide between the points looked at.
                bool drop = Mathf.Min(first, second) < -limit;
                if (Mathf.Max(Mathf.Abs(first), Mathf.Abs(second)) > limit * CloserAt && !Climbs(Place(k), Place(bi * n + bj), ref drop)) continue;
                ways[k] |= (byte)(1 << d);
                if (drop) drops[k] |= (byte)(1 << d);
            }
        }

        /// Is there a trunk or a rock here (and no bridge over it)?
        bool Hits(Vector3 p) => island.InObstacle(p, Clearance, out _) && !OnBridge(p.x, p.z, out _);

        /// Can one climb from a to b, looking closely at the real ground? Also says if it means going down a cliff.
        bool Climbs(Vector3 a, Vector3 b, ref bool drop)
        {
            float len = new Vector2(b.x - a.x, b.z - a.z).magnitude;
            int steps = Mathf.CeilToInt(len / Fine);
            float was = a.y, limit = Island.MaxClimb * len / steps;
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps, y = GroundY(Mathf.Lerp(a.x, b.x, t), Mathf.Lerp(a.z, b.z, t));
                if (y - was > limit) return false;
                if (was - y > limit) drop = true;
                was = y;
            }
            return true;
        }

        void Flood(int start, bool[] seen, bool backwards)
        {
            var queue = new Queue<int>();
            seen[start] = true;
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int k = queue.Dequeue(), i = k / n, j = k % n;
                for (int d = 0; d < 8; d++)
                {
                    int a = i + DI[d], b = j + DJ[d];
                    if (a < 0 || b < 0 || a >= n || b >= n) continue;
                    int m = a * n + b;
                    if (seen[m]) continue;
                    if (backwards ? (ways[m] & (1 << Back[d])) == 0 : (ways[k] & (1 << d)) == 0) continue;
                    seen[m] = true;
                    queue.Enqueue(m);
                }
            }
        }

        bool Good(int k) => fromHome[k] && toHome[k];

        Vector3 Place(int k) => new Vector3(-Island.Extent + k / n * Grid, high[Middle(k)], -Island.Extent + k % n * Grid);

        /// The nearest square (that passes the test) to a point, or -1 if there is none within this far.
        int NearestSquare(Vector3 p, float within, System.Func<int, bool> test)
        {
            int ci = Mathf.RoundToInt((p.x + Island.Extent) / Grid), cj = Mathf.RoundToInt((p.z + Island.Extent) / Grid), best = -1;
            int rings = Mathf.CeilToInt(within / Grid);
            float bestD = within * within;
            for (int r = 0; r <= rings; r++)
            {
                // (A ring further out can't be nearer than this.)
                if (best >= 0 && (r - 1) * Grid > Mathf.Sqrt(bestD)) break;
                for (int i = ci - r; i <= ci + r; i++)
                    for (int j = cj - r; j <= cj + r; j += Mathf.Abs(i - ci) == r ? 1 : Mathf.Max(1, 2 * r))
                    {
                        if (i < 0 || j < 0 || i >= n || j >= n) continue;
                        int k = i * n + j;
                        float x = -Island.Extent + i * Grid - p.x, z = -Island.Extent + j * Grid - p.z, d = x * x + z * z;
                        if (d <= bestD && test(k)) { bestD = d; best = k; }
                    }
            }
            return best;
        }

        // ---------- The ground, with bridges and walls ----------

        static float ToStrip(Strip s, float x, float z, out float along)
        {
            var a = new Vector2(s.a.x, s.a.z);
            var ab = new Vector2(s.b.x, s.b.z) - a;
            var p = new Vector2(x, z);
            along = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-4f, ab.sqrMagnitude));
            return (a + ab * along - p).magnitude;
        }

        /// Is there a bridge here, and how high is it?
        public bool OnBridge(float x, float z, out float y)
        {
            foreach (var b in bridges)
                if (ToStrip(b, x, z, out float t) <= b.width * 0.5f) { y = Mathf.Lerp(b.a.y, b.b.y, t); return true; }
            y = 0f;
            return false;
        }

        /// How high somebody standing here stands: on the ground, or on a bridge.
        public float GroundY(float x, float z)
        {
            float g = Island.Height(x, z);
            return bridges.Count > 0 && OnBridge(x, z, out float y) ? Mathf.Max(g, y) : g;
        }

        /// Can somebody stand here: not in deep water, a trunk, a rock or a wall?
        public bool Stands(Vector3 p)
        {
            if (InWall(p.x, p.z)) return false;
            if (bridges.Count > 0 && OnBridge(p.x, p.z, out _)) return true;
            return island.Walkable(p, Clearance);
        }

        public bool CrossesWall(Vector3 from, Vector3 to)
        {
            if (walls.Count == 0) return false;
            float a2 = (from.x - home.x) * (from.x - home.x) + (from.z - home.z) * (from.z - home.z), b2 = (to.x - home.x) * (to.x - home.x) + (to.z - home.z) * (to.z - home.z);
            // Both inside the ring; or both so far out that the ring isn't between them.
            if (wallNear > 0f && Mathf.Max(a2, b2) < wallNear * wallNear) return false;
            float reach = wallFar + new Vector2(to.x - from.x, to.z - from.z).magnitude;
            if (Mathf.Min(a2, b2) > reach * reach) return false;
            foreach (var w in walls)
            {
                float Side(Vector3 a, Vector3 b, Vector3 p) => (b.x - a.x) * (p.z - a.z) - (b.z - a.z) * (p.x - a.x);
                if (Side(w.a, w.b, from) * Side(w.a, w.b, to) < 0f && Side(from, to, w.a) * Side(from, to, w.b) < 0f) return true;
            }
            return false;
        }

        /// The height between the half squares (much quicker than working out the ground's shape), or on a bridge.
        float QuickY(float x, float z)
        {
            if (bridges.Count > 0 && OnBridge(x, z, out _)) return GroundY(x, z);
            float u = Mathf.Clamp((x + Island.Extent) / Half, 0f, hn - 1.001f), v = Mathf.Clamp((z + Island.Extent) / Half, 0f, hn - 1.001f);
            int i = (int)u, j = (int)v, k = i * hn + j;
            u -= i; v -= j;
            return Mathf.Lerp(Mathf.Lerp(high[k], high[k + 1], v), Mathf.Lerp(high[k + hn], high[k + hn + 1], v), u);
        }

        /// Can one walk straight from a to b, without a cliff, deep water, a rock, a trunk or a wall between?
        public bool Straight(Vector3 a, Vector3 b)
        {
            const float step = Fine;
            var d = new Vector3(b.x - a.x, 0f, b.z - a.z);
            float len = d.magnitude;
            if (len < 0.01f) return true;
            if (walls.Count > 0 && CrossesWall(a, b)) return false;
            int steps = Mathf.CeilToInt(len / step);
            float was = QuickY(a.x, a.z), limit = MaxSlope * len / steps;
            for (int i = 1; i <= steps; i++)
            {
                var p = a + d * (i / (float)steps);
                p.y = QuickY(p.x, p.z);
                float rise = Mathf.Abs(p.y - was);
                if (rise > limit) return false;
                if (rise > limit * CloserAt)
                {
                    var q = a + d * ((i - 1) / (float)steps);
                    if (Mathf.Abs(GroundY(p.x, p.z) - GroundY(q.x, q.z)) > Island.MaxClimb * len / steps) return false;
                }
                was = p.y;
                if (!Stands(p, p.y)) return false;
            }
            return true;
        }

        /// Stands, with the height already known.
        bool Stands(Vector3 p, float y)
        {
            if (InWall(p.x, p.z)) return false;
            if (bridges.Count > 0 && OnBridge(p.x, p.z, out _)) return true;
            return Island.WaterY(p.x, p.z) - y <= Island.WadeDepth && !island.InObstacle(p, Clearance, out _);
        }

        /// The nearest place to p where a member can go (p itself if it's fine). False if there is none within this far.
        public bool Snap(Vector3 p, float within, out Vector3 spot)
        {
            p.y = GroundY(p.x, p.z);
            spot = p;
            int k = NearestSquare(p, within + Grid, Good);
            if (k < 0) return false;
            var near = Place(k);
            if (Stands(p) && Straight(near, p) && Straight(p, near)) return true;
            spot = near;
            return new Vector2(near.x - p.x, near.z - p.z).magnitude <= within;
        }

        // ---------- Finding a way ----------

        /// The way from one place to another, as the corners to walk to one after the other (without `from`). False if
        /// there is no way on foot.
        public bool Find(Vector3 from, Vector3 to, List<Vector3> way)
        {
            way.Clear();
            to.y = GroundY(to.x, to.z);
            int goal = NearestSquare(to, Grid * 1.5f, Good);
            if (goal < 0) return false;
            if (Straight(from, to)) { way.Add(to); return true; }
            int start = NearestSquare(from, 15f, Good);
            if (start < 0 || !Search(start, goal)) return false;
            // Pull it straight: from each corner go on to the furthest of the next few that can be walked to directly.
            rough.Clear();
            foreach (int k in trail) rough.Add(Place(k));
            if (Stands(to) && Straight(rough[rough.Count - 1], to)) rough.Add(to);
            const int ahead = 7;
            var at = from;
            int i = -1;
            while (i < rough.Count - 1)
            {
                int next = i + 1;
                for (int j = Mathf.Min(rough.Count - 1, i + ahead); j > i + 1; j--)
                    if (Straight(at, rough[j])) { next = j; break; }
                i = next;
                at = rough[i];
                way.Add(at);
            }
            return true;
        }

        /// The cheapest trail of squares from start to goal (always the shortest one, as the guess is never too long).
        bool Search(int start, int goal)
        {
            search++;
            heap.Clear();
            int gi = goal / n, gj = goal % n;
            float Guess(int k)
            {
                int i = Mathf.Abs(k / n - gi), j = Mathf.Abs(k % n - gj);
                return Grid * (Mathf.Max(i, j) + 0.4142f * Mathf.Min(i, j));
            }
            stamp[start] = search;
            cost[start] = 0f;
            cameFrom[start] = -1;
            Push(Guess(start), start);
            while (heap.Count > 0)
            {
                int k = Pop();
                if (done[k] == search) continue;
                done[k] = search;
                if (k == goal)
                {
                    trail.Clear();
                    for (int t = goal; t >= 0; t = cameFrom[t]) trail.Add(t);
                    trail.Reverse();
                    return true;
                }
                int i = k / n, j = k % n;
                float y = high[Middle(k)];
                for (int d = 0; d < 8; d++)
                {
                    if ((ways[k] & (1 << d)) == 0) continue;
                    int m = (i + DI[d]) * n + j + DJ[d];
                    if (!toHome[m] || done[m] == search) continue;
                    float len = Grid * (d < 4 ? 1f : 1.4142f), my = high[Middle(m)];
                    if (my < Island.LakeY - 0.2f && WetAt(m, my)) len *= WadeCost;
                    if ((drops[k] & (1 << d)) != 0) len += Mathf.Max(0f, y - my) * DropCost;
                    float c = cost[k] + len;
                    if (stamp[m] == search && c >= cost[m]) continue;
                    stamp[m] = search;
                    cost[m] = c;
                    cameFrom[m] = k;
                    Push(c + Guess(m), m);
                }
            }
            return false;
        }

        bool WetAt(int k, float y)
        {
            float x = -Island.Extent + k / n * Grid, z = -Island.Extent + k % n * Grid;
            return Island.WaterY(x, z) - y > 0.2f;
        }

        // A heap: the square with the least cost so far plus guess is always on top.
        void Push(float f, int k)
        {
            heap.Add((f, k));
            int c = heap.Count - 1;
            while (c > 0)
            {
                int p = (c - 1) / 2;
                if (heap[p].f <= heap[c].f) break;
                (heap[p], heap[c]) = (heap[c], heap[p]);
                c = p;
            }
        }

        int Pop()
        {
            int top = heap[0].k, last = heap.Count - 1;
            heap[0] = heap[last];
            heap.RemoveAt(last);
            int p = 0;
            while (true)
            {
                int c = p * 2 + 1;
                if (c >= last) break;
                if (c + 1 < last && heap[c + 1].f < heap[c].f) c++;
                if (heap[p].f <= heap[c].f) break;
                (heap[p], heap[c]) = (heap[c], heap[p]);
                p = c;
            }
            return top;
        }

        // ---------- Landing spots ----------

        /// A landing spot is no further up from the water than this.
        public const float BeachTop = 2.2f;

        /// Beaches where a raft can land: by the sea, open, reachable on foot, and as far from home and from each other as
        /// the island allows.
        public List<Vector3> Landings(int count)
        {
            var spots = new List<Vector3>();
            for (int a = 0; a < 360; a += 4)
            {
                var way = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                float coast = Island.CoastAt(way.x, way.y);
                for (float t = 0.96f; t > 0.88f; t -= 0.02f)
                {
                    float x = way.x * coast * t, z = way.y * coast * t;
                    var p = new Vector3(x, Island.Height(x, z), z);
                    if (p.y < 0.3f || p.y > BeachTop || Island.Normal(x, z).y < 0.85f || island.InObstacle(p, 3f, out _)) continue;
                    if (!Snap(p, 1f, out var spot)) continue;
                    spots.Add(spot);
                    break;
                }
            }
            var picked = new List<Vector3>();
            while (picked.Count < count && spots.Count > 0)
            {
                float Gap(Vector3 p)
                {
                    float gap = (p - home).magnitude;
                    foreach (var q in picked) gap = Mathf.Min(gap, (p - q).magnitude);
                    return gap;
                }
                var best = spots[0];
                float most = -1f;
                foreach (var p in spots) { float g = Gap(p); if (g > most) { most = g; best = p; } }
                picked.Add(best);
                spots.Remove(best);
            }
            return picked;
        }
    }
}

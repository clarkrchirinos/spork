using System;
using System.Collections.Generic;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Where one can drive and sail, and how to get from one place to another: one net of squares for each island (what climbs better
    /// gets to more places), a coarser one for the whole sea, and the beaches where the two meet.
    public class SeaWays
    {
        /// A place where boats and vehicles meet: on the beach, and out in the water before it. (The water is all one sea there.)
        public class Beach { public IslandCopy isle; public Vector3 land, water; }

        readonly SeaWorld world;
        readonly Dictionary<IslandCopy, LandWays> land = new Dictionary<IslandCopy, LandWays>();
        readonly Dictionary<IslandCopy, List<Beach>> beaches = new Dictionary<IslandCopy, List<Beach>>();
        readonly System.Threading.Tasks.Task<LandWays> sea;
        /// (The sea is looked at while the rest is still being made; whoever needs it sooner waits for it.)
        public SeaWays(SeaWorld w) { world = w; sea = System.Threading.Tasks.Task.Run(() => new LandWays(w)); }

        /// Told when the net of an island has just been made: what stands there has still to be marked in it.
        public Action<IslandCopy> fresh;
        public LandWays On(IslandCopy isle)
        {
            if (land.TryGetValue(isle, out var l)) return l;
            land[isle] = l = new LandWays(isle);
            fresh?.Invoke(isle);
            return l;
        }
        /// Those that are there already.
        public LandWays Known(IslandCopy isle) => land.TryGetValue(isle, out var l) ? l : null;
        public LandWays At(Vector3 p) => On(world.Nearest(p));
        public LandWays Sea => sea.Result;
        /// The net something moves on that is there now.
        public LandWays Of(Vehicle v) => v.Boat ? Sea : At(v.at);

        /// The nearest place on the open sea.
        public Vector3 Afloat(Vector3 p) => Sea.Snap(p, 0, world.islands[0].at + Vector3.right * (SeaWorld.Reach - 20f));

        /// Where one can land on an island, all round it.
        public List<Beach> Beaches(IslandCopy isle)
        {
            // (First the net: making it asks for the beaches, too.)
            var ways = On(isle);
            if (beaches.TryGetValue(isle, out var all)) return all;
            beaches[isle] = all = new List<Beach>();
            var far = Afloat(world.islands[0].at + Vector3.right * SeaWorld.Reach);
            for (int i = 0; i < isle.coast.Length; i += 4)
            {
                var c = isle.coast[i];
                var along = Vector3.ProjectOnPlane(isle.coast[(i + 3) % isle.coast.Length] - isle.coast[(i + isle.coast.Length - 3) % isle.coast.Length], Vector3.up).normalized;
                var out_ = Vector3.Cross(Vector3.up, along);
                if (Vector3.Dot(out_, c - isle.at) < 0f) out_ = -out_;
                Vector3? dry = null, wet = null;
                for (float d = 5f; d <= 13f && dry == null; d += 1.5f) { var p = c - out_ * d; if (ways.Open(p, 0) && ways.Wide(p)) dry = new Vector3(p.x, isle.Height(p.x, p.z), p.z); }
                for (float d = 5f; d <= 20f && wet == null; d += 1.5f) { var p = c + out_ * d; if (Sea.Open(p, 0) && Sea.Joined(p, far, 0)) wet = new Vector3(p.x, 0f, p.z); }
                if (dry.HasValue && wet.HasValue) all.Add(new Beach { isle = isle, land = dry.Value, water = wet.Value });
            }
            return all;
        }

        /// The beach that is best for getting from one place on an island to another. grade: how well they climb. to: across the water (null: no matter).
        public Beach BeachFor(IslandCopy isle, Vector3 whence, int grade, Vector3? to)
        {
            var ways = On(isle);
            Beach best = null;
            float least = float.MaxValue;
            var spot = ways.Snap(whence, grade);
            foreach (var b in Beaches(isle))
            {
                float far = Flat(b.land - spot) + (to.HasValue ? 0.6f * Flat(b.water - to.Value) : 0f) + (ways.Joined(b.land, spot, grade) ? 0f : 5000f);
                if (far < least) (least, best) = (far, b);
            }
            return best;
        }
        static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;

        /// From every city there is a road to the sea that everybody can drive, however steep the land round it is.
        public void Road(IslandCopy isle, Vector3 city)
        {
            var ways = On(isle);
            var from = ways.Snap(city + Vector3.back * 9f, 0);
            var near = new List<Beach>(Beaches(isle));
            if (near.Exists(b => ways.Joined(from, b.land, 0))) return;
            near.Sort((a, b) => Flat(a.land - from).CompareTo(Flat(b.land - from)));
            foreach (var b in near) if (ways.Cut(from, b.land)) return;
        }
    }

    /// The net of one island, or of the whole sea.
    public class LandWays
    {
        /// How wide its squares are: of an island, and of the sea; and how deep the water has to be for boats, and how far from the shallows they stay.
        public const float LandGrid = 3f, SeaGrid = 6f, Draught = 1.1f, Offing = 4.5f;
        readonly float Grid;
        /// (null: it is the sea.)
        readonly SeaWorld water;
        /// How steep the ground may be for each grade of climbing, how deep the water, and how much room a vehicle needs beside trees and rocks, and beside houses.
        public static readonly float[] Steep = { 0.42f, 0.68f, 1.02f };
        public const float Wade = 0.35f, Room = 1.35f, HouseRoom = 0.8f;
        public const int Grades = 3;
        /// (Cliff: too steep for everybody, unless a road was cut there.)
        const byte Cliff = Grades, Never = 9;
        const float SteepRoad = 1.9f;

        public readonly IslandCopy isle;
        readonly int n;
        readonly Vector2 corner;
        /// Which grade one needs for a square (Never: nobody gets there); and the same with the buildings that stand now.
        readonly byte[] land, need;
        /// How much longer a way through it counts (streets are the quickest).
        readonly float[] slow;
        /// For each grade: which piece of connected land a square belongs to (0: none).
        readonly int[][] piece = new int[Grades][];
        bool changed = true;
        readonly List<Vector3> houses = new List<Vector3>();

        // The search's own notes.
        readonly float[] cost;
        readonly int[] from, stamp, done;
        int search;
        readonly List<(float f, int k)> heap = new List<(float, int)>();
        readonly List<int> trail = new List<int>();

        static readonly int[] DI = { 1, -1, 0, 0, 1, 1, -1, -1 }, DJ = { 0, 0, 1, -1, 1, -1, 1, -1 };

        public LandWays(IslandCopy isle) : this(LandGrid, CreatureStage.Island.Extent - LandGrid, isle.at, isle, null) { }
        public LandWays(SeaWorld world) : this(SeaGrid, SeaWorld.Reach, Vector3.zero, null, world) { }

        LandWays(float grid, float reach, Vector3 middle, IslandCopy isle, SeaWorld world)
        {
            this.isle = isle;
            (Grid, water) = (grid, world);
            n = Mathf.FloorToInt(reach * 2f / Grid);
            corner = new Vector2(middle.x - reach, middle.z - reach);
            land = new byte[n * n];
            cost = new float[n * n];
            (from, stamp, done) = (new int[n * n], new int[n * n], new int[n * n]);
            System.Threading.Tasks.Parallel.For(0, n, i => { for (int j = 0; j < n; j++) land[i * n + j] = Look(corner.x + i * Grid, corner.y + j * Grid); });
            need = (byte[])land.Clone();
            slow = new float[n * n];
            Array.Fill(slow, 1f);
        }

        float Height(float x, float z) => isle != null ? isle.Height(x, z) : CreatureStage.Island.SeaY;

        byte Look(float x, float z)
        {
            if (isle == null)
            {
                bool Deep(float px, float pz, float least) => water.Depth(px, pz) >= least && water.Water(px, pz) < CreatureStage.Island.SeaY + 0.5f;
                if (!Deep(x, z, Draught)) return Never;
                for (int i = 0; i < 8; i++) { float turn = i * Mathf.PI / 4f; if (!Deep(x + Mathf.Cos(turn) * Offing, z + Mathf.Sin(turn) * Offing, Draught * 0.6f)) return Never; }
                return 0;
            }
            const float d = 1.3f;
            float h = isle.Height(x, z);
            if (isle.Depth(x, z) > Wade || isle.Blocked(new Vector3(x, h, z), Room)) return Never;
            float a = isle.Height(x + d, z), b = isle.Height(x - d, z), c = isle.Height(x, z + d), e = isle.Height(x, z - d);
            // (The steepest of the four halves too: a step can hide between two level places.)
            float most = Mathf.Max(Mathf.Sqrt((a - b) * (a - b) + (c - e) * (c - e)) / (2f * d), Mathf.Max(Mathf.Max(Mathf.Abs(a - h), Mathf.Abs(b - h)), Mathf.Max(Mathf.Abs(c - h), Mathf.Abs(e - h))) / d);
            for (byte g = 0; g < Grades; g++) if (most <= Steep[g]) return g;
            return most <= SteepRoad ? Cliff : Never;
        }

        /// The buildings and streets of the cities on it have changed. round: places nobody can drive through (y: how wide); roads: where it is quick, and how wide.
        public void Settle(IEnumerable<Vector3> round, IEnumerable<Vector3> roads)
        {
            Array.Copy(land, need, land.Length);
            Array.Fill(slow, 1.35f);
            void Each(Vector3 p, float r, Action<int> what)
            {
                for (int i = Mathf.Max(0, Mathf.CeilToInt((p.x - r - corner.x) / Grid)); i <= Mathf.Min(n - 1, Mathf.FloorToInt((p.x + r - corner.x) / Grid)); i++)
                    for (int j = Mathf.Max(0, Mathf.CeilToInt((p.z - r - corner.y) / Grid)); j <= Mathf.Min(n - 1, Mathf.FloorToInt((p.z + r - corner.y) / Grid)); j++)
                    {
                        float x = corner.x + i * Grid - p.x, z = corner.y + j * Grid - p.z;
                        if (x * x + z * z <= r * r) what(i * n + j);
                    }
            }
            houses.Clear();
            houses.AddRange(round);
            foreach (var p in round) Each(p, p.y + HouseRoom, k => need[k] = Never);
            foreach (var p in roads) Each(p, p.y, k => { slow[k] = 1f; });
            changed = true;
        }

        /// Makes a road from a to b through what is only too steep, by the gentlest way there is. False: there is none.
        public bool Cut(Vector3 a, Vector3 b)
        {
            int start = Nearest(a, k => need[k] <= Cliff), goal = Nearest(b, k => need[k] <= Cliff);
            if (start < 0 || goal < 0 || !Search(start, goal, Cliff)) return false;
            foreach (int k in trail)
                for (int d = -1; d < 4; d++)
                {
                    int i = k / n + (d < 0 ? 0 : DI[d]), j = k % n + (d < 0 ? 0 : DJ[d]), m = i * n + j;
                    if (i >= 0 && j >= 0 && i < n && j < n && need[m] <= Cliff) land[m] = need[m] = 0;
                }
            return changed = true;
        }

        void Pieces()
        {
            changed = false;
            var queue = new Queue<int>();
            for (int g = 0; g < Grades; g++)
            {
                var p = piece[g] ??= new int[n * n];
                Array.Clear(p, 0, p.Length);
                int next = 0;
                for (int s = 0; s < p.Length; s++)
                {
                    if (p[s] != 0 || need[s] > g) continue;
                    p[s] = ++next;
                    queue.Enqueue(s);
                    while (queue.Count > 0)
                    {
                        int k = queue.Dequeue();
                        for (int d = 0; d < 8; d++) if (Next(k, d, g, out int m) && p[m] == 0) { p[m] = next; queue.Enqueue(m); }
                    }
                }
            }
        }

        /// The square next to it in this direction, if one can drive there. (Not between two things that touch at their corners.)
        bool Next(int k, int d, int grade, out int m)
        {
            int i = k / n + DI[d], j = k % n + DJ[d];
            m = i * n + j;
            if (i < 0 || j < 0 || i >= n || j >= n || need[m] > grade) return false;
            return d < 4 || need[k / n * n + j] <= grade && need[i * n + k % n] <= grade;
        }

        int Square(Vector3 p) => Mathf.Clamp(Mathf.RoundToInt((p.x - corner.x) / Grid), 0, n - 1) * n + Mathf.Clamp(Mathf.RoundToInt((p.z - corner.y) / Grid), 0, n - 1);
        Vector3 Place(int k) { float x = corner.x + k / n * Grid, z = corner.y + k % n * Grid; return new Vector3(x, Height(x, z), z); }

        /// Is there room round it, too?
        public bool Wide(Vector3 p) { for (int i = 0; i < 4; i++) if (!Open(p + new Vector3(DI[i], 0f, DJ[i]) * Grid, 0)) return false; return true; }

        /// Can such a vehicle be there?
        public bool Open(Vector3 p, int grade) => need[Square(p)] <= grade;

        /// (The squares are coarse: right beside a house one has to look more closely.)
        public bool Clear(Vector3 p) { foreach (var h in houses) { float x = h.x - p.x, z = h.z - p.z; if (x * x + z * z < h.y * h.y) return false; } return true; }

        /// The nearest square to a place that passes the test, or -1.
        int Nearest(Vector3 p, Func<int, bool> test, int rings = 400)
        {
            int s = Square(p), ci = s / n, cj = s % n, best = -1;
            float least = float.MaxValue;
            for (int r = 0; r <= rings && r < n; r++)
            {
                if (best >= 0 && (r - 1) * Grid > Mathf.Sqrt(least)) break;
                for (int i = ci - r; i <= ci + r; i++)
                    for (int j = cj - r; j <= cj + r; j += Mathf.Abs(i - ci) == r ? 1 : Mathf.Max(1, 2 * r))
                    {
                        if (i < 0 || j < 0 || i >= n || j >= n) continue;
                        int k = i * n + j;
                        float x = corner.x + i * Grid - p.x, z = corner.y + j * Grid - p.z, d = x * x + z * z;
                        if (d < least && test(k)) (least, best) = (d, k);
                    }
            }
            return best;
        }

        /// The nearest place to p where such a vehicle can be; if whence is given: that it can get to from there.
        public Vector3 Snap(Vector3 p, int grade, Vector3? whence = null)
        {
            if (changed) Pieces();
            var mine = piece[grade];
            int here = 0;
            if (whence.HasValue) { int s = Nearest(whence.Value, k => mine[k] != 0); if (s >= 0) here = mine[s]; }
            if (Open(p, grade) && (here == 0 || mine[Square(p)] == here)) return new Vector3(p.x, Height(p.x, p.z), p.z);
            int best = Nearest(p, k => here == 0 ? mine[k] != 0 : mine[k] == here);
            return best < 0 ? p : Place(best);
        }

        public bool Joined(Vector3 a, Vector3 b, int grade)
        {
            if (changed) Pieces();
            int s = piece[grade][Square(a)];
            return s != 0 && s == piece[grade][Square(b)];
        }

        /// Can one drive straight from a to b?
        public bool Straight(Vector3 a, Vector3 b, int grade)
        {
            float len = new Vector2(b.x - a.x, b.z - a.z).magnitude;
            int steps = Mathf.CeilToInt(len / 0.75f);
            for (int i = 0; i <= steps; i++) { var p = Vector3.Lerp(a, b, i / (float)Mathf.Max(1, steps)); if (!Open(p, grade) || i > 2 && !Clear(p)) return false; }
            return true;
        }

        /// The way, as the corners to drive to one after the other (without a). It ends as near to b as such a vehicle can get.
        public bool Find(Vector3 a, Vector3 b, int grade, List<Vector3> way)
        {
            way.Clear();
            if (changed) Pieces();
            var mine = piece[grade];
            int start = Nearest(a, k => mine[k] != 0);
            if (start < 0) return false;
            var to = Snap(b, grade, a);
            int goal = Square(to);
            if (mine[goal] != mine[start]) goal = start;
            if (!Search(start, goal, grade)) return false;
            // Pulled straight: from each corner on to the furthest of the next few one can drive to directly.
            var at = a;
            int i0 = -1;
            while (i0 < trail.Count - 1)
            {
                int next = i0 + 1;
                for (int j = Mathf.Min(trail.Count - 1, i0 + 9); j > i0 + 1; j--) if (Same(i0 + 1, j) && Straight(at, Place(trail[j]), grade)) { next = j; break; }
                at = Place(trail[i0 = next]);
                way.Add(at);
            }
            if (way.Count > 0 && Open(to, grade)) way[way.Count - 1] = to; else way.Add(to);
            return true;
        }

        /// (Not off a street to save a few steps.)
        bool Same(int i, int j) { for (int k = i; k <= j; k++) if (slow[trail[k]] != slow[trail[i]]) return false; return true; }

        bool Search(int start, int goal, int grade)
        {
            search++;
            heap.Clear();
            int gi = goal / n, gj = goal % n;
            float Guess(int k) { int i = Mathf.Abs(k / n - gi), j = Mathf.Abs(k % n - gj); return Grid * (Mathf.Max(i, j) + 0.4142f * Mathf.Min(i, j)); }
            (stamp[start], cost[start], from[start]) = (search, 0f, -1);
            Push(Guess(start), start);
            while (heap.Count > 0)
            {
                int k = Pop();
                if (done[k] == search) continue;
                done[k] = search;
                if (k == goal) { trail.Clear(); for (int t = goal; t >= 0; t = from[t]) trail.Add(t); trail.Reverse(); return true; }
                for (int d = 0; d < 8; d++)
                {
                    if (!Next(k, d, grade, out int m) || done[m] == search) continue;
                    float c = cost[k] + Grid * (d < 4 ? 1f : 1.4142f) * (slow[m] + need[m] * (grade == Cliff ? 1.5f : 0.35f));
                    if (stamp[m] == search && c >= cost[m]) continue;
                    (stamp[m], cost[m], from[m]) = (search, c, k);
                    Push(c + Guess(m), m);
                }
            }
            return false;
        }

        void Push(float f, int k)
        {
            heap.Add((f, k));
            for (int c = heap.Count - 1; c > 0;) { int p = (c - 1) / 2; if (heap[p].f <= heap[c].f) break; (heap[p], heap[c]) = (heap[c], heap[p]); c = p; }
        }

        int Pop()
        {
            int top = heap[0].k, last = heap.Count - 1;
            heap[0] = heap[last];
            heap.RemoveAt(last);
            for (int p = 0; ;)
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
    }
}

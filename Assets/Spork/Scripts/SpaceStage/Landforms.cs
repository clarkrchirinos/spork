using System.Collections.Generic;
using System.Threading.Tasks;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// The shape of the land where you come down on a planet: only numbers, so other cores can work them out. The ship stands in the middle.
    public class Landforms
    {
        /// How far the land reaches from its middle, the gap between two points, how many points a side; and how far one can walk from the ship.
        public const float Extent = 270f, Step = 1.5f, Walk = 245f;
        public const int Side = (int)(Extent * 2f / Step) + 1;
        /// How deep one can wade, and how steep one can climb (as on the island).
        public const float Wade = Island.WadeDepth, Climb = Island.MaxClimb;
        /// Flat ground for the ship: all flat to here, and out to there a little.
        public const float Flat = 15f, Eased = 34f;
        /// How coarse the way finding is.
        public const float Cell = 3f;
        public const int Cells = (int)(Extent * 2f / Cell);

        public struct Rock { public Vector2 at; public float radius, top, foot; }

        public readonly PlanetPlan plan;
        /// The water stands at 0 (if there is any). The storm planets have clouds there instead: nobody wades in those.
        public readonly bool water, clouds;
        public float[] height;
        public Color[] colour;
        /// How soft (x, grass grows there) and how rocky (y) each point is.
        public Vector2[] kind;
        public readonly List<Rock> rocks = new List<Rock>();
        /// Where one can get to from the ship; and from where there would be no way back, so that one can climb anything there.
        public bool[] reached, easy;
        /// From each square, the neighbors one can walk to (bits: right, left, ahead, back).
        public byte[] ways;
        public float share;
        Vector2 shift;
        /// Which piece of the planet's land this is.
        public Vector2 Shift => shift;
        float level, land, wet = 1f;
        /// The middle of the town of those who live here, on flat ground of its own, with an easy way there from the ship.
        public readonly bool hasTown;
        public readonly Vector2 town;
        float townLevel;
        /// (Your own towns grow, so they have more room.)
        readonly float TownFlat = 28f, TownEased = 43f;
        List<int>[] near;
        const float NearCell = 9f;
        readonly int nears = Mathf.CeilToInt(Extent * 2f / NearCell);

        public Landforms(PlanetPlan p)
        {
            plan = p;
            clouds = p.kind == PlanetKind.Storm;
            water = !clouds && p.sea.a > 0.05f;
            hasTown = (p.people >= 0 || p.houses > 0) && !clouds;
            // (Behind the ship: that is where one walks out.)
            float a = (Mathf.Repeat(p.seed.x * 7.31f + p.index * 0.37f, 1f) - 0.5f) * 0.9f;
            if (hasTown) town = new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * Village.Far;
            if (p.Yours) (town, TownFlat, TownEased) = (p.townAt, Village.OwnWide, Village.OwnWide + 15f);
        }

        /// How far from the way between the ship and the town, and how far along it (0..1).
        float OffWay(float x, float z, out float along)
        {
            along = Mathf.Clamp01((x * town.x + z * town.y) / town.sqrMagnitude);
            float dx = x - town.x * along, dz = z - town.y * along;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }
        /// Nothing grows or lies about in the town, or on the way there.
        public bool InTown(float x, float z, float clear)
        {
            if (!hasTown) return false;
            float dx = x - town.x, dz = z - town.y, r = TownFlat + 1f + clear;
            return dx * dx + dz * dz < r * r || OffWay(x, z, out _) < 2.6f + clear * 0.7f;
        }

        // ---------- Noise ----------

        static float N(float x, float z, float seed) => Mathf.PerlinNoise(x + 531.7f + seed * 13.31f, z + 747.3f + seed * 7.77f) * 2f - 1f;
        static float Fbm(float x, float z, int sizes, float seed)
        {
            float s = 0f, a = 0.55f;
            for (int i = 0; i < sizes; i++) { s += a * N(x, z, seed + i * 3.1f); (x, z) = (x * 1.62f - z * 1.21f, x * 1.21f + z * 1.62f); a *= 0.5f; }
            return s;
        }
        static float Smooth(float a, float b, float v) { float t = Mathf.Clamp01((v - a) / (b - a)); return t * t * (3f - 2f * t); }
        static float Hash(int x, int z, float seed) { float v = Mathf.Sin(x * 127.1f + z * 311.7f + seed * 74.7f) * 43758.547f; return v - Mathf.Floor(v); }

        /// Round holes with a raised rim, one in most squares of this size.
        static float Dents(float x, float z, float size, float seed, float many)
        {
            float h = 0f;
            int cx = Mathf.FloorToInt(x / size), cz = Mathf.FloorToInt(z / size);
            for (int i = cx - 1; i <= cx + 1; i++)
                for (int j = cz - 1; j <= cz + 1; j++)
                {
                    if (Hash(i, j, seed) > many) continue;
                    float r = size * (0.2f + 0.24f * Hash(i, j, seed + 1f)), px = (i + 0.3f + 0.4f * Hash(i, j, seed + 2f)) * size, pz = (j + 0.3f + 0.4f * Hash(i, j, seed + 3f)) * size;
                    float d = Mathf.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz)) / r;
                    if (d > 1.9f) continue;
                    h += (d < 1f ? (d * d - 1f) * 0.3f : 0f) * r + Mathf.Exp(-(d - 1f) * (d - 1f) * 20f) * r * 0.1f;
                }
            return h;
        }

        /// Cells of many sides: the middle of the one a place is in, and how near its edge that is.
        static float Cells2(float x, float z, float size, float seed, out float mx, out float mz)
        {
            float a = 1e9f, b = 1e9f;
            int cx = Mathf.FloorToInt(x / size), cz = Mathf.FloorToInt(z / size);
            (mx, mz) = (x, z);
            for (int i = cx - 1; i <= cx + 1; i++)
                for (int j = cz - 1; j <= cz + 1; j++)
                {
                    float px = (i + 0.2f + 0.6f * Hash(i, j, seed)) * size, pz = (j + 0.2f + 0.6f * Hash(i, j, seed + 1f)) * size, d = Mathf.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
                    if (d < a) { (b, a, mx, mz) = (a, d, px, pz); } else b = Mathf.Min(b, d);
                }
            return b - a;
        }

        // ---------- The shape ----------

        /// How high the land is before the ship's place is made flat and the water is let in.
        float Raw(float x, float z)
        {
            float s = plan.seed.x, h;
            x += shift.x;
            z += shift.y;
            float wx = x + 16f * N(x * 0.013f, z * 0.013f, s + 40f), wz = z + 16f * N(x * 0.013f, z * 0.013f, s + 50f);
            // (The homes of the three giants: dunes with flat pans between them, a forest floor, plains.)
            if (plan.lair == Lair.Wastes)
            {
                float a = s * 1.7f, t = (x * Mathf.Cos(a) + z * Mathf.Sin(a)) * 0.026f + N(x * 0.009f, z * 0.009f, s) * 1.4f, k = Mathf.Repeat(t, 1f);
                float crest = k < 0.7f ? Smooth(0f, 1f, k / 0.7f) : Smooth(0f, 1f, (1f - k) / 0.3f);
                return crest * 8f * Smooth(-0.25f, 0.4f, N(x * 0.008f, z * 0.008f, s + 6f)) + Fbm(x * 0.007f, z * 0.007f, 2, s + 8f) * 6f + Fbm(x * 0.12f, z * 0.12f, 2, s + 70f) * 0.3f;
            }
            if (plan.lair == Lair.Woods) return Fbm(x * 0.009f, z * 0.009f, 3, s) * 9f + Fbm(x * 0.07f, z * 0.07f, 2, s + 70f) * 0.7f;
            if (plan.lair == Lair.Plains) return Fbm(x * 0.0065f, z * 0.0065f, 2, s) * 9f + Fbm(x * 0.05f, z * 0.05f, 2, s + 70f) * 0.45f;
            switch (clouds ? Landform.Plateaus : plan.form)
            {
                case Landform.Islands: { float f = Fbm(x * 0.0105f, z * 0.0105f, 4, s); h = f * 17f + Mathf.Max(0f, f - 0.12f) * 24f; break; }
                case Landform.Canyons:
                {
                    // (Their walls are steep in one place and gentle in another.)
                    float wide = 0.05f + 0.24f * Smooth(-0.2f, 0.4f, N(x * 0.012f, z * 0.012f, s + 3f));
                    float a = Mathf.Abs(N(wx * 0.0085f, wz * 0.0085f, s)), b = Mathf.Abs(N(wx * 0.017f, wz * 0.017f, s + 9f));
                    float deep = Smooth(0.07f, 0.07f + wide, a) * Mathf.Lerp(0.55f, 1f, Smooth(0.06f, 0.06f + wide, b));
                    float up = 19f * deep;
                    // Layers in the walls.
                    float f = up / 3.8f;
                    h = Mathf.Lerp(up, (Mathf.Floor(f) + Smooth(0.45f, 0.95f, f - Mathf.Floor(f))) * 3.8f, 0.7f) + Fbm(x * 0.02f, z * 0.02f, 3, s + 5f) * 4f;
                    break;
                }
                case Landform.Terraces:
                {
                    float f = (14f + Fbm(wx * 0.0092f, wz * 0.0092f, 3, s) * 24f) / 3.3f;
                    h = (Mathf.Floor(f) + Smooth(0.62f, 0.97f, f - Mathf.Floor(f))) * 3.3f;
                    break;
                }
                case Landform.Craters: h = Dents(x, z, 118f, s, 0.8f) + Dents(x, z, 47f, s + 7f, 0.62f) + Dents(x, z, 19f, s + 15f, 0.5f) + Fbm(x * 0.011f, z * 0.011f, 3, s) * 6f; break;
                case Landform.Arches: h = Fbm(x * 0.012f, z * 0.012f, 3, s) * 10f + Smooth(0.42f, 0.5f, N(wx * 0.016f, wz * 0.016f, s + 4f)) * 6f; break;
                case Landform.Dunes:
                {
                    float a = s * 1.7f, t = (x * Mathf.Cos(a) + z * Mathf.Sin(a)) * 0.034f + N(x * 0.009f, z * 0.009f, s) * 1.5f + N(x * 0.03f, z * 0.03f, s + 2f) * 0.16f;
                    float k = Mathf.Repeat(t, 1f), crest = k < 0.7f ? Smooth(0f, 1f, k / 0.7f) : Smooth(0f, 1f, (1f - k) / 0.3f);
                    h = crest * 8.5f * Mathf.Clamp01(0.62f + 0.7f * N(x * 0.011f, z * 0.011f, s + 6f)) + Fbm(x * 0.008f, z * 0.008f, 2, s + 8f) * 8f;
                    break;
                }
                case Landform.Needles: h = Fbm(x * 0.014f, z * 0.014f, 4, s) * 11f; break;
                case Landform.Columns:
                {
                    // Steps with many sides: gentle in some places, like an organ's pipes in others.
                    float edge = Cells2(x, z, 9.5f, s, out float mx, out float mz), wild = Smooth(0f, 0.45f, N(x * 0.012f, z * 0.012f, s + 3f));
                    float f = Fbm(mx * 0.011f, mz * 0.011f, 3, s) * 17f + (Hash(Mathf.RoundToInt(mx * 8f), Mathf.RoundToInt(mz * 8f), s) - 0.5f) * Mathf.Lerp(1.3f, 8f, wild);
                    float round = Fbm(x * 0.011f, z * 0.011f, 3, s) * 17f;
                    h = Mathf.Lerp(round, Mathf.Round(f / 1.1f) * 1.1f, Smooth(0f, 1.6f, edge));
                    break;
                }
                case Landform.Cones:
                {
                    h = Fbm(x * 0.012f, z * 0.012f, 3, s) * 6f;
                    foreach (var (size, seed) in new[] { (150f, 11f), (64f, 19f) })
                    {
                        int cx = Mathf.FloorToInt(x / size), cz = Mathf.FloorToInt(z / size);
                        for (int i = cx - 1; i <= cx + 1; i++)
                            for (int j = cz - 1; j <= cz + 1; j++)
                            {
                                if (Hash(i, j, s + seed) > 0.74f) continue;
                                float r = size * (0.3f + 0.16f * Hash(i, j, s + seed + 1f)), px = (i + 0.3f + 0.4f * Hash(i, j, s + seed + 2f)) * size, pz = (j + 0.3f + 0.4f * Hash(i, j, s + seed + 3f)) * size;
                                float d = Mathf.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz)) / r;
                                if (d >= 1f) continue;
                                float up = r * 0.62f * Mathf.Pow(1f - d, 1.25f), rim = r * 0.62f * Mathf.Pow(0.76f, 1.25f);
                                h += d < 0.24f ? Mathf.Lerp(rim * 0.62f, rim, Smooth(0.05f, 0.24f, d)) : up;
                            }
                    }
                    break;
                }
                case Landform.Swirls:
                {
                    const float size = 104f;
                    int cx = Mathf.FloorToInt(x / size), cz = Mathf.FloorToInt(z / size);
                    float px = (cx + 0.42f + 0.16f * Hash(cx, cz, s)) * size, pz = (cz + 0.42f + 0.16f * Hash(cx, cz, s + 1f)) * size, r = Mathf.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
                    float way = Hash(cx, cz, s + 2f) > 0.5f ? 1f : -1f, t = r / 13f + way * Mathf.Atan2(z - pz, x - px) / 6.2832f + Hash(cx, cz, s + 3f), k = Mathf.Abs(Mathf.Repeat(t, 1f) * 2f - 1f);
                    // (Highest in the middle; a way leads in between the ridges.)
                    h = Fbm(x * 0.01f, z * 0.01f, 3, s) * 9f + Smooth(0.35f, 0.85f, k) * Mathf.Lerp(9f, 3f, r / 46f) * Smooth(47f, 36f, r) * Smooth(2f, 8f, r);
                    break;
                }
                case Landform.Pools:
                {
                    float edge = Cells2(wx, wz, 21f, s, out float mx, out float mz), f = Fbm(mx * 0.0095f, mz * 0.0095f, 3, s) * 24f;
                    // (Its rims have gaps.)
                    float shut = Smooth(-0.2f, 0.15f, N(x * 0.035f, z * 0.035f, s + 8f));
                    h = Mathf.Lerp(Fbm(wx * 0.0095f, wz * 0.0095f, 3, s) * 24f, Mathf.Round(f / 1.7f) * 1.7f + Smooth(4.5f, 1.4f, edge) * 0.95f - Smooth(5f, 9f, edge) * 0.8f, shut);
                    break;
                }
                default:
                {
                    float f = Fbm(wx * 0.0086f, wz * 0.0086f, 3, s), soft = 0.03f + 0.12f * Smooth(0f, 0.5f, N(x * 0.013f, z * 0.013f, s + 3f));
                    h = Smooth(-0.12f, -0.12f + soft, f) * 10f + Smooth(0.14f, 0.14f + soft, f) * 10f + Fbm(x * 0.03f, z * 0.03f, 2, s + 5f) * 1.8f;
                    break;
                }
            }
            // What each kind adds of its own.
            switch (plan.kind)
            {
                case PlanetKind.Moss: h += (1f - Mathf.Abs(N(x * 0.085f, z * 0.085f, s + 60f))) * 1.7f; break;
                case PlanetKind.Reef: h += Smooth(0.1f, 0.5f, N(x * 0.07f, z * 0.07f, s + 61f)) * 2.2f; break;
                case PlanetKind.Hollow: h -= 7f * Smooth(0.34f, 0.52f, N(x * 0.034f, z * 0.034f, s + 62f)); break;
                case PlanetKind.Crystal: { float f = N(x * 0.045f, z * 0.045f, s + 63f) * 4f; h += (Mathf.Floor(f) + Smooth(0.75f, 1f, f - Mathf.Floor(f))) * 0.8f; break; }
                case PlanetKind.Ash: h += Smooth(0.09f, 0f, Mathf.Abs(N(x * 0.021f, z * 0.021f, s + 64f))) * -1.6f; break;
                case PlanetKind.Salt: h *= 0.62f; break;
                case PlanetKind.Marsh: h = h * 0.5f + N(x * 0.05f, z * 0.05f, s + 65f) * 1.5f; break;
                case PlanetKind.Bloom: h = h * 0.85f + (1f - Mathf.Abs(N(x * 0.04f, z * 0.04f, s + 66f))) * 1.2f; break;
                case PlanetKind.Rust: { float f = N(x * 0.03f, z * 0.03f, s + 67f) * 3f; h += (Mathf.Floor(f) + Smooth(0.85f, 1f, f - Mathf.Floor(f))) * 0.7f; break; }
            }
            return h + Fbm(x * 0.12f, z * 0.12f, 2, s + 70f) * 0.42f;
        }

        /// As it is for good: with the ship's place made flat. (Also out where nobody walks.)
        public float Shape(float x, float z)
        {
            float h = Raw(x, z) - level, r = Mathf.Sqrt(x * x + z * z);
            // (At the bottom of canyons are shallow rivers that one can wade through: they are the ways there.)
            if (water && plan.form == Landform.Canyons && h < 0f) h = -0.6f * (1f - Mathf.Exp(h / 0.6f));
            if (hasTown)
            {
                float off = OffWay(x, z, out float along);
                if (off < 16f) h = Mathf.Lerp(Mathf.Lerp(land, townLevel, Smooth(0.25f, 0.65f, along)), h, Smooth(4f, 16f, off));
                float d = Mathf.Sqrt((x - town.x) * (x - town.x) + (z - town.y) * (z - town.y));
                if (d < TownEased) h = Mathf.Lerp(townLevel, h, Smooth(TownFlat, TownEased, d));
            }
            return r > Eased ? h : Mathf.Lerp(land, h, Smooth(Flat, Eased, r));
        }

        /// Everything worked out: finds the best spot of a few to come down on.
        public void Work(System.Func<Landforms, List<Rock>> stand)
        {
            var dice = new System.Random((int)(plan.seed.x * 1000f) + plan.index * 77 + 5);
            float best = -1f;
            Vector2 where = default;
            for (int turn = 0; ; turn++)
            {
                // (Once you have changed something there, it stays that piece of land; the water only comes as high as leaves you ways to go.)
                bool settled = plan.landing != null, last = turn == (settled ? 4 : 10);
                if (settled) (shift, wet) = (plan.landing.Value, 1f - turn * 0.2f);
                else shift = last ? where : new Vector2((float)dice.NextDouble() - 0.5f, (float)dice.NextDouble() - 0.5f) * 2600f;
                Level();
                Heights();
                Ways();
                if (last || share > (settled ? 0.5f : 0.6f)) break;
                if (share > best) (best, where) = (share, shift);
            }
            // (Things leave room to get by, so the ways stay nearly the same.)
            rocks.AddRange(stand(this));
            near = null;
            Ways();
            Colours();
        }

        /// So much of the land as the plan says lies under the water; without any it is just above 0.
        void Level()
        {
            var all = new List<float>();
            for (float x = -Extent; x <= Extent; x += 27f) for (float z = -Extent; z <= Extent; z += 27f) all.Add(Raw(x, z));
            all.Sort();
            float under = clouds ? 0.42f : water ? Mathf.Clamp(plan.sea.a * 0.82f, 0.08f, 0.46f) * wet : 0f;
            level = under > 0f ? all[(int)(under * (all.Count - 1))] + (clouds ? 5f : 0f) : all[0] - 2f;
            float mean = 0f;
            for (int i = 0; i < 12; i++) mean += Raw(Mathf.Cos(i * 0.5236f) * Flat, Mathf.Sin(i * 0.5236f) * Flat) / 12f;
            land = Mathf.Max(mean - level, under > 0f ? (clouds ? 6f : 1.7f) : 0.5f);
            if (!hasTown) return;
            mean = 0f;
            for (int i = 0; i < 12; i++) mean += Raw(town.x + Mathf.Cos(i * 0.5236f) * 20f, town.y + Mathf.Sin(i * 0.5236f) * 20f) / 12f;
            townLevel = Mathf.Max(Mathf.Clamp(mean - level, land - 6f, land + 6f), under > 0f ? 1.7f : 0.5f);
        }

        void Heights()
        {
            var h = new float[Side * Side];
            Parallel.For(0, Side, j => { for (int i = 0; i < Side; i++) h[j * Side + i] = Shape(i * Step - Extent, j * Step - Extent); });
            height = h;
        }

        /// How high the ground is: exactly as it is drawn (every square is two triangles). Further out: the shape itself.
        public float Height(float x, float z)
        {
            float u = (x + Extent) / Step, v = (z + Extent) / Step;
            if (u < 0f || v < 0f || u >= Side - 1 || v >= Side - 1) return Shape(x, z);
            int i = (int)u, j = (int)v, k = j * Side + i;
            u -= i;
            v -= j;
            float b = height[k + 1], c = height[k + Side];
            return u + v < 1f ? height[k] + (b - height[k]) * u + (c - height[k]) * v : height[k + Side + 1] + (c - height[k + Side + 1]) * (1f - u) + (b - height[k + Side + 1]) * (1f - v);
        }
        public float Depth(float x, float z) => water || clouds ? -Height(x, z) : -99f;
        public Vector3 Normal(float x, float z, float e = 0.8f) => new Vector3(Height(x - e, z) - Height(x + e, z), 2f * e, Height(x, z - e) - Height(x, z + e)).normalized;

        // ---------- What stands there ----------

        void Sort()
        {
            var all = new List<int>[nears * nears];
            int At(float v) => Mathf.Clamp(Mathf.FloorToInt((v + Extent) / NearCell), 0, nears - 1);
            for (int i = 0; i < rocks.Count; i++)
            {
                float r = rocks[i].radius + 2.5f;
                for (int x = At(rocks[i].at.x - r); x <= At(rocks[i].at.x + r); x++)
                    for (int z = At(rocks[i].at.y - r); z <= At(rocks[i].at.y + r); z++) (all[z * nears + x] ??= new List<int>()).Add(i);
            }
            near = all;
        }
        static readonly List<int> nothing = new List<int>();
        public List<int> Near(float x, float z)
        {
            if (near == null) Sort();
            int i = Mathf.FloorToInt((x + Extent) / NearCell), j = Mathf.FloorToInt((z + Extent) / NearCell);
            return i < 0 || j < 0 || i >= nears || j >= nears ? nothing : near[j * nears + i] ?? nothing;
        }
        /// (For things that come later, such as the ship's legs.)
        public void Add(Rock r) { rocks.Add(r); near = null; }

        // ---------- Where one can go ----------

        public static int CellOf(float x, float z) => Mathf.Clamp((int)((z + Extent) / Cell), 0, Cells - 1) * Cells + Mathf.Clamp((int)((x + Extent) / Cell), 0, Cells - 1);
        public static Vector2 Middle(int c) => new Vector2((c % Cells + 0.5f) * Cell - Extent, (c / Cells + 0.5f) * Cell - Extent);
        bool Deep(float x, float z) => Depth(x, z) > (clouds ? -0.6f : Wade);

        /// Is this square free to stand on: not deep under water, not in a rock, near enough to the ship?
        bool Open(int c)
        {
            var p = Middle(c);
            if (p.sqrMagnitude > Walk * Walk || Deep(p.x, p.y)) return false;
            foreach (int i in Near(p.x, p.y)) if ((rocks[i].at - p).sqrMagnitude < (rocks[i].radius + 0.7f) * (rocks[i].radius + 0.7f)) return false;
            return true;
        }

        void Ways()
        {
            int n = Cells * Cells;
            var open = new bool[n];
            if (near == null) Sort();
            Parallel.For(0, n, c => open[c] = Open(c));
            // Which of the neighbors one can walk to, step by step.
            var ways = this.ways = new byte[n];
            int Next(int c, int way) => c + (way == 0 ? 1 : way == 1 ? -1 : way == 2 ? Cells : -Cells);
            Parallel.For(0, n, c =>
            {
                if (!open[c]) return;
                int x = c % Cells, z = c / Cells;
                for (int way = 0; way < 4; way++)
                {
                    if (way == 0 && x == Cells - 1 || way == 1 && x == 0 || way == 2 && z == Cells - 1 || way == 3 && z == 0) continue;
                    int to = Next(c, way);
                    if (!open[to]) continue;
                    Vector2 a = Middle(c), b = Middle(to);
                    float was = Height(a.x, a.y);
                    bool fine = true;
                    for (int i = 1; i <= 6 && fine; i++) { var p = Vector2.Lerp(a, b, i / 6f); float h = Height(p.x, p.y); fine = (h - was) / (Cell / 6f) < Climb * 0.94f && !Deep(p.x, p.y); was = h; }
                    if (fine) ways[c] |= (byte)(1 << way);
                }
            });
            bool[] Flood(bool back)
            {
                var got = new bool[n];
                var todo = new Stack<int>();
                int from = CellOf(0f, 0f);
                got[from] = true;
                todo.Push(from);
                while (todo.Count > 0)
                {
                    int c = todo.Pop(), x = c % Cells, z = c / Cells;
                    for (int way = 0; way < 4; way++)
                    {
                        if (way == 0 && x == Cells - 1 || way == 1 && x == 0 || way == 2 && z == Cells - 1 || way == 3 && z == 0) continue;
                        int to = Next(c, way);
                        if (got[to] || !((back ? ways[to] & 1 << (way ^ 1) : ways[c] & 1 << way) != 0)) continue;
                        got[to] = true;
                        todo.Push(to);
                    }
                }
                return got;
            }
            var out_ = Flood(false);
            var home = Flood(true);
            int can = 0, dry = 0;
            easy = new bool[n];
            for (int c = 0; c < n; c++)
            {
                if (open[c]) dry++;
                if (out_[c] && home[c]) can++;
                easy[c] = !home[c];
            }
            reached = out_;
            share = can / (float)Mathf.Max(dry, (int)(n * 0.3f));
        }

        // ---------- Colors ----------

        void Colours()
        {
            colour = new Color[Side * Side];
            kind = new Vector2[Side * Side];
            float least = float.MaxValue, most = float.MinValue;
            foreach (float h in height) { least = Mathf.Min(least, h); most = Mathf.Max(most, h); }
            if (water || clouds) least = -0.5f;
            (low, high) = (least, Mathf.Max(least + 6f, most));
            Parallel.For(0, Side, j => { for (int i = 0; i < Side; i++) colour[j * Side + i] = Ground(i * Step - Extent, j * Step - Extent, out kind[j * Side + i]); });
        }
        float low, high;

        /// How much the ground is trodden down: between the houses, and on the way to the town.
        public float Trod(float x, float z)
        {
            if (!hasTown) return 0f;
            float d = Mathf.Sqrt((x - town.x) * (x - town.x) + (z - town.y) * (z - town.y)), off = OffWay(x, z, out _), s = plan.seed.y;
            return Mathf.Max(Smooth(TownFlat + 2f, TownFlat - 8f, d + 3f * N(x * 0.12f, z * 0.12f, s + 81f)), Smooth(2.4f, 1.1f, off + 0.7f * N(x * 0.2f, z * 0.2f, s + 82f)) * Smooth(13f, 20f, Mathf.Sqrt(x * x + z * z)));
        }

        /// How much grass (or moss) a planet's soft ground has.
        float Grown => Mathf.Max(plan.green * 0.9f, Own);
        float Own => plan.kind switch { PlanetKind.Moss => 1f, PlanetKind.Sea => 0.95f, PlanetKind.Reef => 0.3f, PlanetKind.Glow => 0.75f, PlanetKind.Bloom => 1f, PlanetKind.Marsh => 1f, PlanetKind.Spring => 0.55f, _ => 0f };

        public Color Ground(float x, float z, out Vector2 kind)
        {
            float h = Height(x, z), s = plan.seed.y, k = Mathf.InverseLerp(low, high, h) + 0.17f * Fbm(x * 0.03f, z * 0.03f, 3, s);
            float slope = 1f - Normal(x, z, 1.5f).y, rocky = Smooth(0.13f, 0.3f, slope + 0.05f * N(x * 0.1f, z * 0.1f, s + 3f));
            var c = Color.Lerp(plan.low, plan.mid, Smooth(0.02f, 0.42f, k));
            c = Color.Lerp(c, plan.high, Smooth(0.5f, 0.95f, k));
            // Patches of another shade.
            c = Color.Lerp(c, Color.Lerp(plan.high, plan.mid, 0.3f), 0.4f * Smooth(0.15f, 0.6f, Fbm(x * 0.017f, z * 0.017f, 2, s + 9f)));
            if (plan.kind == PlanetKind.Bloom)
            {
                // Meadows of three colors run into each other, with green ways between.
                float a = Fbm(x * 0.021f, z * 0.021f, 3, s + 21f), b = Fbm(x * 0.026f, z * 0.026f, 3, s + 31f);
                var other = new Color(Mathf.Min(1f, plan.mid.g * 1.05f), plan.mid.b * 0.95f, Mathf.Min(1f, plan.mid.r * 1.05f));
                c = Color.Lerp(plan.mid, other, Smooth(0.02f, 0.14f, a));
                c = Color.Lerp(c, new Color(1f, 0.8f, 0.36f), Smooth(0.16f, 0.26f, b) * 0.85f);
                c = Color.Lerp(c, plan.high, Smooth(0.1f, 0.24f, -b) * 0.8f);
                c = Color.Lerp(c, plan.low, Smooth(0.07f, 0.02f, Mathf.Abs(N(x * 0.018f, z * 0.018f, s + 41f))) * 0.85f);
            }
            else if (plan.kind == PlanetKind.Spring)
            {
                // Round the hot water: blue, green, yellow, red, and pale stone beyond.
                float d = h + 0.45f * Fbm(x * 0.09f, z * 0.09f, 3, s + 51f);
                Color[] rings = { new Color(0.03f, 0.3f, 0.5f), new Color(0.05f, 0.62f, 0.66f), new Color(0.32f, 0.66f, 0.22f), new Color(0.98f, 0.76f, 0.12f), new Color(0.86f, 0.34f, 0.08f), new Color(0.6f, 0.22f, 0.1f) };
                float at = Mathf.Clamp((d + 1.9f) / 0.85f, 0f, 4.999f);
                c = Color.Lerp(Color.Lerp(rings[(int)at], rings[(int)at + 1], Smooth(0.2f, 0.8f, at - (int)at)), c, Smooth(2.1f, 3.1f, d));
            }
            var stone = Color.Lerp(plan.low, plan.high, 0.35f) * 0.85f;
            c = Color.Lerp(c, stone, rocky * 0.8f);
            float grass = Grown * (1f - rocky) * Smooth(0.7f, 2.2f, water ? h : 9f) * (plan.kind == PlanetKind.Reef ? Smooth(0f, 0.3f, N(x * 0.04f, z * 0.04f, s + 12f)) : 1f);
            if (plan.kind == PlanetKind.Spring) grass *= Smooth(3f, 4.6f, h);
            else if (water) c = Color.Lerp(c, Color.Lerp(plan.low, plan.sea, 0.2f), Smooth(0.7f, -0.2f, h) * 0.6f);
            if (hasTown)
            {
                // Trodden ground between the houses, and on the way there.
                float trod = Trod(x, z);
                c = Color.Lerp(c, Color.Lerp(Color.Lerp(plan.mid, plan.high, 0.6f), new Color(0.85f, 0.76f, 0.62f), 0.55f) * (0.93f + 0.07f * N(x * 0.5f, z * 0.5f, s + 83f)), trod * 0.85f);
                grass *= 1f - trod;
            }
            c.a = grass;
            kind = new Vector2(grass, rocky);
            return c;
        }
    }
}

using System;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Which islands there are in the sea of a game, what kind of land each is, its outline, and where it lies. Yours is the first, in the middle.
    [Serializable]
    public class SeaPlan
    {
        public const int Many = 7;
        /// How far the others may be from yours at most, from middle to middle; and the least width of a strait between two islands.
        public const float Farthest = 640f, Strait = 60f;

        public int[] maps, kinds, outlines;
        public float[] turns;
        public Vector3[] at;

        /// The same sea every time for the same island of yours. (It changes the island in use, so whoever calls it sets that afterwards.)
        public static SeaPlan For(int yours)
        {
            var dice = new System.Random(unchecked(yours * 7919 + 101));
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            void Mix(int[] x) { for (int i = x.Length - 1; i > 0; i--) { int k = dice.Next(i + 1); (x[i], x[k]) = (x[k], x[i]); } }
            var plan = new SeaPlan { maps = new int[Many], kinds = new int[Many], outlines = new int[Many], turns = new float[Many], at = new Vector3[Many] };
            plan.maps[0] = yours;
            // (Only one mountain of fire.)
            var others = new[] { LandKind.Walls, LandKind.Guns, LandKind.Best, LandKind.Usual, LandKind.Walls, LandKind.Best };
            Mix(others);
            // Every outline once. The mountain of fire needs a broad one.
            var outlines = new[] { Coastline.Long, Coastline.Horseshoe, Coastline.Arms, Coastline.Hourglass, Coastline.Starfish, Coastline.Drop };
            Mix(outlines);
            int fire = Array.IndexOf(others, LandKind.Guns), broad = Array.IndexOf(outlines, dice.Next(2) == 0 ? Coastline.Long : Coastline.Horseshoe);
            (outlines[fire], outlines[broad]) = (outlines[broad], outlines[fire]);
            for (int i = 1; i < Many; i++)
            {
                plan.kinds[i] = others[i - 1];
                plan.outlines[i] = outlines[i - 1];
                for (int tries = 0; tries < 2000; tries++)
                {
                    int map = dice.Next(1, int.MaxValue);
                    if (Array.IndexOf(plan.maps, map, 0, i) >= 0) continue;
                    plan.maps[i] = map;
                    plan.turns[i] = R(0f, 360f);
                    plan.Use(i);
                    bool whole = Whole();
                    Island.Give(map, LandKind.Usual, Color.white);
                    if (whole) break;
                }
            }
            plan.Place(R(0f, 360f), dice);
            return plan;
        }

        /// Has the island in use everything in its place, with the mountain of fire well inside the coast?
        public static bool Whole()
        {
            if (Island.Land.volcano > 0f)
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 6f;
                    var p = Island.VolcanoSpot + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (Island.VolcanoWide * 0.8f);
                    if (Island.Out(p.x, p.y) > 0.97f) return false;
                }
            return Island.Whole(out _);
        }

        // ---------- Where they lie ----------

        const int Ways = 120;

        /// The others start far out, all round yours, and come nearer until only straits are left between them.
        void Place(float turn, System.Random dice)
        {
            var coast = new float[Many][];
            for (int i = 0; i < Many; i++)
            {
                Use(i);
                coast[i] = new float[Ways];
                for (int k = 0; k < Ways; k++) { float a = k * 2f * Mathf.PI / Ways; coast[i][k] = Island.CoastAt(Mathf.Cos(a), Mathf.Sin(a)); }
                if (i > 0) Island.Give(maps[i], LandKind.Usual, Color.white);
            }
            // How far an island reaches towards another one.
            float Reach(int i, Vector3 way)
            {
                float most = 0f;
                for (int k = 0; k < Ways; k++) { float a = k * 2f * Mathf.PI / Ways; most = Mathf.Max(most, coast[i][k] * (Mathf.Cos(a) * way.x + Mathf.Sin(a) * way.z)); }
                return most;
            }
            // (Each stays on its own side of the line half way between two: there the land's pictures meet, see LandIsle in Land.hlsl.)
            bool Free(int i, Vector3 p)
            {
                for (int k = 0; k < Many; k++)
                {
                    if (k == i) continue;
                    var way = at[k] - p;
                    float half = way.magnitude * 0.5f - Strait * 0.5f;
                    way.Normalize();
                    if (Reach(i, way) > half || Reach(k, -way) > half) return false;
                }
                return true;
            }
            var far = new float[Many];
            var side = new float[Many];
            var middle = new float[Many];
            Vector3 Spot(float d, float a) => Quaternion.Euler(0f, a, 0f) * Vector3.forward * d;
            for (int i = 1; i < Many; i++) { far[i] = 900f; middle[i] = side[i] = turn + i * 60f + ((float)dice.NextDouble() - 0.5f) * 16f; at[i] = Spot(far[i], side[i]); }
            for (bool moved = true; moved;)
            {
                moved = false;
                for (int i = 1; i < Many; i++)
                    foreach (float s in new[] { 0f, 2f, -2f })
                    {
                        if (Mathf.Abs(side[i] + s - middle[i]) > 15f) continue;
                        var p = Spot(far[i] - 6f, side[i] + s);
                        if (!Free(i, p)) continue;
                        (far[i], side[i], at[i], moved) = (far[i] - 6f, side[i] + s, p, true);
                        break;
                    }
            }
        }

        /// Makes island number i the one in use, with its kind of land.
        public void Use(int i)
        {
            if (i > 0) Island.Give(maps[i], kinds[i], TribeColours.All[(maps[i] & 0xffff) % TribeColours.All.Length], Coastline.Make(outlines[i], turns[i]));
            Island.Use(maps[i]);
        }
    }
}

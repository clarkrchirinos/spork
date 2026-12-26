using System;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Which islands there are in the sea of a game, what kind of land each is, and where it lies. Yours is the first, in the middle.
    [Serializable]
    public class SeaPlan
    {
        public const int Many = 7;
        /// How far the others are from yours, from middle to middle; and how near to each other any two may be.
        public const float Nearest = 650f, Farthest = 850f, Apart = 640f;

        public int[] maps, kinds;
        public Vector3[] at;

        /// The same sea every time for the same island of yours. (It changes the island in use, so whoever calls it sets that afterwards.)
        public static SeaPlan For(int yours)
        {
            var dice = new System.Random(unchecked(yours * 7919 + 101));
            float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
            var plan = new SeaPlan { maps = new int[Many], kinds = new int[Many], at = new Vector3[Many] };
            plan.maps[0] = yours;
            // (Only one mountain of fire.)
            var others = new[] { LandKind.Walls, LandKind.Guns, LandKind.Best, LandKind.Usual, LandKind.Walls, LandKind.Best };
            for (int i = others.Length - 1; i > 0; i--) { int k = dice.Next(i + 1); (others[i], others[k]) = (others[k], others[i]); }
            for (int i = 1; i < Many; i++)
            {
                plan.kinds[i] = others[i - 1];
                for (int tries = 0; tries < 300; tries++)
                {
                    int map = dice.Next(1, int.MaxValue);
                    if (Array.IndexOf(plan.maps, map, 0, i) >= 0) continue;
                    plan.maps[i] = map;
                    plan.Use(i);
                    bool whole = Island.Whole(out _);
                    Island.Give(map, LandKind.Usual, Color.white);
                    if (whole) break;
                }
            }
            for (int tries = 0; tries < 500; tries++)
            {
                float turn = R(0f, 360f);
                for (int i = 1; i < Many; i++) plan.at[i] = Quaternion.Euler(0f, turn + i * 60f + R(-7f, 7f), 0f) * Vector3.forward * R(Nearest + 1f, Farthest - 1f);
                if (plan.Clear) break;
            }
            return plan;
        }

        /// No two islands are too near to each other.
        public bool Clear
        {
            get
            {
                for (int i = 0; i < at.Length; i++) for (int k = 0; k < i; k++) if ((at[i] - at[k]).magnitude < Apart) return false;
                return true;
            }
        }

        /// Makes island number i the one in use, with its kind of land.
        public void Use(int i)
        {
            if (i > 0) Island.Give(maps[i], kinds[i], TribeColours.All[(maps[i] & 0xffff) % TribeColours.All.Length]);
            Island.Use(maps[i]);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace Spork.Gameplay
{
    /// Which frame it is, for things that are looked up once in a frame.
    public static class PoolFrame
    {
        /// Checks that run whole frames themselves say here which one it is. (Otherwise they see every change at once.)
        public static int? held;

        /// The frame now, or -1 when there are no frames (then everything is looked up afresh).
        public static int Now => held ?? (Application.isPlaying ? Time.frameCount : -1);
    }

    /// The pool divided into squares, to find what is near a spot without looking at everything there is. With a hundred cells
    /// and four hundred things in the water, looking at everything was most of the work of a frame.
    public class PoolGrid<T> where T : Component
    {
        /// How wide a square is and how many there are each way. (What is outside counts as in the outermost squares.)
        const float Side = 10f;
        const int Across = 28;
        /// Things move a little after they were put in their squares.
        const float Slack = 1f;

        readonly List<T>[] squares = new List<T>[Across * Across];
        readonly List<int> used = new List<int>();
        int frame = -1;

        static int Square(float x) => Mathf.Clamp(Mathf.FloorToInt(x / Side) + Across / 2, 0, Across - 1);

        /// Everything was moved: look again, even in the same frame.
        public void Forget() => frame = -1;

        /// Puts everything that is there in its square, once in a frame. True if it did.
        public bool Fill(List<T> all)
        {
            int now = PoolFrame.Now;
            if (now >= 0 && now == frame) return false;
            frame = now;
            foreach (int s in used) squares[s].Clear();
            used.Clear();
            foreach (var one in all)
            {
                if (one == null || !one.gameObject.activeSelf) continue;
                var p = one.transform.position;
                int s = Square(p.z) * Across + Square(p.x);
                var square = squares[s] ??= new List<T>();
                if (square.Count == 0) used.Add(s);
                square.Add(one);
            }
            return true;
        }

        /// Everything this close to a spot, and some that is a bit farther: the caller looks how far exactly.
        public void Near(Vector3 at, float reach, List<T> into)
        {
            into.Clear();
            reach += Slack;
            int x0 = Square(at.x - reach), x1 = Square(at.x + reach), z0 = Square(at.z - reach), z1 = Square(at.z + reach);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    var square = squares[z * Across + x];
                    if (square != null && square.Count > 0) into.AddRange(square);
                }
        }
    }
}

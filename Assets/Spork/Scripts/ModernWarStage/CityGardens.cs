using System.Collections.Generic;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// What people put round their houses by themselves: paths to the doors, hedges and flower beds, tubs with little trees along
    /// the streets, and stalls and benches on the square. It takes no room from anything you build: it makes way.
    public static class CityGardens
    {
        static readonly Color Leaf = new Color(0.3f, 0.5f, 0.22f), Tub = new Color(0.5f, 0.32f, 0.2f), Path = new Color(0.78f, 0.69f, 0.58f), Cream = new Color(0.97f, 0.92f, 0.8f), Earth = new Color(0.32f, 0.22f, 0.18f),
            Pale = new Color(0.72f, 0.53f, 0.34f);
        static readonly Color[] Blooms = { new Color(1f, 0.55f, 0.55f), new Color(1f, 0.85f, 0.38f), new Color(0.98f, 0.96f, 0.9f), new Color(1f, 0.62f, 0.3f) };
        static readonly Color[] Wares = { new Color(0.9f, 0.4f, 0.25f), new Color(1f, 0.78f, 0.3f), new Color(0.55f, 0.72f, 0.3f), new Color(0.75f, 0.35f, 0.5f) };

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// All of it, seen from the middle of the city.
        public static Works Plant(City c)
        {
            var w = new Works();
            foreach (var b in c.buildings) if (b.Done) Yard(w, c, b);
            Along(w, c);
            // (The square of a city that others have built has its hall in the middle.)
            if (c.old == null) Square(w, c);
            return w;
        }

        /// Whether something this wide can stand there; own: the building it belongs to.
        static bool Clear(City c, Vector3 p, float r, City.Building own = null)
        {
            if (Flat(p - c.at).magnitude < Streets.Square + r) return false;
            if (c.streets.Nearest(p).far < Streets.Half + 0.3f + r) return false;
            foreach (var b in c.buildings) if (b != own && Flat(b.at - p).magnitude < b.Info.radius + r) return false;
            foreach (var h in c.stands) if (Flat(h - p).magnitude < h.y + r) return false;
            return c.isle.Depth(p.x, p.z) < -0.4f && !c.isle.Blocked(p, r);
        }

        /// The next pieces stand on the ground there, turned so.
        static void At(Works w, City c, Vector3 p, float yaw, float up = -0.08f) => w.at = Matrix4x4.TRS(c.streets.Lay(p, up), Quaternion.Euler(0f, yaw, 0f), Vector3.one);

        static void Yard(Works w, City c, City.Building b)
        {
            if (b.kind == CityKind.Harbour) return;
            var turn = Quaternion.Euler(0f, b.yaw, 0f);
            float r = b.Info.radius;
            var dice = new System.Random((int)(b.at.x * 31f + b.at.z * 17f));
            // The path from the door to the street.
            if (b.kind != CityKind.Airfield && b.kind != CityKind.Yard)
            {
                var near = c.streets.Nearest(b.at);
                float from = r * (b.kind == CityKind.Hut ? 0.7f : 0.55f), to = r + 1.1f, half = b.kind == CityKind.Hall ? 1.3f : b.kind == CityKind.Joy ? 1f : 0.62f;
                w.at = Matrix4x4.identity;
                w.Of(Works.Cobbles, Path);
                var on = new Vector2[4];
                for (float d = from; d < to; d += 0.45f)
                {
                    float e = Mathf.Min(d + 0.45f, to);
                    Vector3 P(float ahead, float side) => c.streets.Lay(b.at + turn * V(side, 0f, ahead), 0.1f);
                    (on[0], on[1], on[2], on[3]) = (new Vector2(-half, d), new Vector2(-half, e), new Vector2(half, e), new Vector2(half, d));
                    w.laid = on;
                    w.Flat(Vector3.down * 500f, P(d, -half), P(e, -half), P(e, half), P(d, half));
                    w.laid = null;
                }
            }
            if (b.kind == CityKind.Home || b.kind == CityKind.Hut || b.kind == CityKind.Hall)
            {
                // Beds of flowers at both sides of the door.
                float beside = b.kind == CityKind.Hall ? 2.6f : 1.35f, front = b.kind == CityKind.Hall ? r + 0.4f : r * 0.98f;
                foreach (float s in new[] { -1f, 1f })
                    for (int i = 0; i < (b.kind == CityKind.Hall ? 4 : 2); i++)
                    {
                        var p = b.at + turn * V(s * (beside + i * 0.8f), 0f, front - i * i * 0.18f);
                        if (Clear(c, p, 0.05f, b)) Bed(w, c, p, dice);
                    }
            }
            if (b.kind == CityKind.Home)
            {
                // A hedge round the back, as far as there is room.
                for (float a = 62f; a <= 298f; a += 14.5f)
                {
                    var out_ = turn * Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                    var p = b.at + out_ * (r + 0.95f);
                    if (!Clear(c, p, 0.25f, b)) continue;
                    At(w, c, p, b.yaw + a);
                    w.Of(Works.Leaves, Color.Lerp(Leaf, new Color(0.45f, 0.6f, 0.25f), (float)dice.NextDouble())).Ball(V(0f, 0.34f, 0f), V(0.56f, 0.46f + (float)dice.NextDouble() * 0.08f, 0.34f), 10, 6);
                }
                // Behind the house: a tree, or the washing.
                var back = b.at + turn * V(r * 0.5f, 0f, -r - 0.1f);
                if (Clear(c, back, 0.3f, b)) Tree(w, c, back, 0.9f + (float)dice.NextDouble() * 0.3f, c.colours);
            }
            if (b.kind == CityKind.Workshop || b.kind == CityKind.Yard)
            {
                // Logs and barrels beside it.
                var p = b.at + turn * V(-r - 0.5f, 0f, -0.6f);
                if (Clear(c, p, 0.7f, b))
                {
                    At(w, c, p, b.yaw + 90f, 0f);
                    for (int row = 0; row < 3; row++)
                        for (int i = 0; i < 4 - row; i++)
                        {
                            var was = w.at;
                            w.at = was * Matrix4x4.TRS(V(-0.95f, 0.2f + row * 0.34f, (i - (3 - row) * 0.5f) * 0.4f), Quaternion.Euler(0f, 0f, -90f), Vector3.one);
                            w.Of(Craft.Kind.Wood, i % 2 == 0 ? Tub : Color.Lerp(Tub, Pale, 0.4f)).Round(Vector3.zero, 9, (0f, 0f), (0f, 0.19f), (1.9f, 0.19f));
                            w.at = was;
                        }
                }
                p = b.at + turn * V(r + 0.35f, 0f, 1.6f);
                if (Clear(c, p, 0.4f, b)) { At(w, c, p, 0f); w.Of(Craft.Kind.Wood, Pale).Round(Vector3.zero, 11, (0f, 0.33f), (0.45f, 0.42f), (0.9f, 0.33f), (0.92f, 0.28f)); }
            }
            w.at = Matrix4x4.identity;
        }

        static void Bed(Works w, City c, Vector3 p, System.Random dice)
        {
            At(w, c, p, 0f);
            w.Of(Craft.Kind.Stone, Earth).Ball(Vector3.up * 0.06f, V(0.5f, 0.17f, 0.5f), 10, 5);
            w.Of(Works.Leaves, Leaf);
            for (int k = 0; k < 4; k++) { float a = k * 1.57f + 0.5f; w.Ball(V(Mathf.Cos(a) * 0.24f, 0.24f, Mathf.Sin(a) * 0.24f), V(0.18f, 0.2f, 0.18f), 6, 4); }
            int first = dice.Next(Blooms.Length);
            for (int k = 0; k < 5; k++) { float a = k * 1.26f; w.Of(Craft.Kind.Painted, Blooms[(first + k % 2) % Blooms.Length]).Ball(V(Mathf.Cos(a) * 0.26f, 0.42f + k % 2 * 0.07f, Mathf.Sin(a) * 0.26f), V(0.1f, 0.08f, 0.1f), 7, 4); }
        }

        static void Tree(Works w, City c, Vector3 p, float s, CityBuildings.Colours colours)
        {
            At(w, c, p, 0f);
            w.Of(Craft.Kind.Wood, colours.second).Round(Vector3.zero, 10, (0f, 0.36f * s), (0.5f * s, 0.44f * s), (0.55f * s, 0.44f * s), (0.5f * s, 0.36f * s));
            w.Of(Craft.Kind.Wood, Tub).Round(Vector3.up * 0.4f * s, 6, (0f, 0.09f * s), (1f * s, 0.06f * s));
            w.Of(Works.Leaves, Leaf).Ball(Vector3.up * 1.55f * s, V(0.62f, 0.62f, 0.62f) * s, 11, 7);
            w.Of(Works.Leaves, Color.Lerp(Leaf, new Color(0.5f, 0.65f, 0.28f), 0.6f)).Ball(Vector3.up * 2.15f * s, V(0.4f, 0.4f, 0.4f) * s, 9, 6);
        }

        /// Little trees and benches along the streets, where the lanterns leave room.
        static void Along(Works w, City c)
        {
            for (int s = c.streets.given; s < c.streets.all.Count; s++)
            {
                var way = c.streets.all[s].way;
                for (int i = 8, k = 0; i < way.Length - 1; i += 8, k++)
                {
                    float side = k % 2 == 0 ? 1f : -1f;
                    var out_ = Streets.Side(way, i) * side;
                    var p = way[i] + out_ * (Streets.Half + 0.95f);
                    if (!Clear(c, p, 0.45f)) continue;
                    if (k % 3 == 2) Bench(w, c, p, Quaternion.LookRotation(-out_).eulerAngles.y); else Tree(w, c, p, 1f, c.colours);
                }
            }
            w.at = Matrix4x4.identity;
        }

        static void Bench(Works w, City c, Vector3 p, float yaw)
        {
            At(w, c, p, yaw, 0f);
            w.Of(Craft.Kind.Stone, new Color(0.62f, 0.57f, 0.53f));
            foreach (float x in new[] { -0.6f, 0.6f }) w.Box(V(x, -0.1f, 0f), 0.18f, 0.5f, 0.4f);
            w.Of(Craft.Kind.Wood, Pale).Box(V(0f, 0.4f, 0f), 1.6f, 0.09f, 0.46f);
            w.Box(V(0f, 0.62f, -0.22f), 1.6f, 0.3f, 0.07f);
        }

        /// The square: stalls and benches along its edge, where nobody has to pass.
        static void Square(Works w, City c)
        {
            int stalls = 0, benches = 0;
            var taken = new List<Vector3>();
            foreach (var s in c.streets.all) { taken.Add(s.way[0]); taken.Add(s.way[s.way.Length - 1]); }
            foreach (var b in c.buildings) if (Flat(b.at - c.at).magnitude < Streets.Square + b.Info.radius + 2f) taken.Add(c.at + Flat(b.at - c.at).normalized * Streets.Square);
            foreach (var p in c.Lamps) taken.Add(p);
            for (int i = 0; i < 30; i++)
            {
                float a = i * 132f % 360f;
                var out_ = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                var p = c.at + out_ * (Streets.Square - 1.1f);
                bool stall = stalls < 3;
                if (!stall && benches >= 4) break;
                if (taken.Exists(q => Flat(q - p).magnitude < (stall ? 3f : 2f))) continue;
                taken.Add(p);
                if (stall) Stall(w, c, p, a + 180f, stalls++); else { Bench(w, c, p, a + 180f); benches++; }
            }
            w.at = Matrix4x4.identity;
        }

        static void Stall(Works w, City c, Vector3 p, float yaw, int which)
        {
            At(w, c, p, yaw, 0.1f);
            w.Of(Craft.Kind.Wood, Tub);
            foreach (float x in new[] { -1.05f, 1.05f }) { w.Round(V(x, 0f, -0.55f), 7, (0f, 0.07f), (2.45f, 0.06f)); w.Round(V(x, 0f, 0.6f), 7, (0f, 0.07f), (2f, 0.06f)); }
            w.Of(Craft.Kind.Wood, Pale).Box(V(0f, 0f, 0.25f), 2.1f, 0.85f, 0.7f);
            CityBuildings.Awning(w, V(0f, 2.45f, -0.6f), 2.5f, 1.5f, 0.45f, which == 0 ? c.colours.accent : which == 1 ? c.colours.main : Wares[1], Cream, 8);
            for (int i = 0; i < 4; i++)
            {
                w.Of(Craft.Kind.Wood, Tub).Box(V(-0.78f + i * 0.52f, 0.85f, 0.25f), 0.46f, 0.14f, 0.6f);
                w.Of(Craft.Kind.Painted, Wares[(i + which) % Wares.Length]);
                for (int k = 0; k < 6; k++) w.Ball(V(-0.88f + i * 0.52f + k % 2 * 0.2f, 1.03f + (k == 5 ? 0.09f : 0f), 0.06f + k / 2 * 0.19f), Vector3.one * 0.105f, 7, 5);
            }
        }
    }
}

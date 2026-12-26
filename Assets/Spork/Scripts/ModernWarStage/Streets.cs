using System.Collections.Generic;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// The streets of a city, and the round square they come from. Each is pulled out of the square or of another street, bends
    /// once on its way, and lies on the land as it is.
    public class Streets
    {
        /// Half as wide as a street, how far its points are apart, how wide the square is, and how long one pull can be.
        public const float Half = 1.7f, Step = 1.25f, Square = 11f, Shortest = 5f, Longest = 42f;
        /// This near to a street the pull begins or ends on it.
        public const float Catch = 3.6f;
        /// The middle line of the ring that the square is, for whatever stands beside it.
        const float Ring = Square - Half;

        public class Street
        {
            public Vector3[] way;
            /// What it comes from: another street and the point of it, or the square (-1).
            public int from = -1, at;
        }
        public readonly List<Street> all = new List<Street>();
        public readonly Vector3 mid;
        readonly IslandCopy isle;

        public Streets(Vector3 middle, IslandCopy land) => (mid, isle) = (middle, land);

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static float Far(Vector3 a, Vector3 b) => Flat(a - b).magnitude;
        public Vector3 On(Vector3 p) => new Vector3(p.x, isle.Height(p.x, p.z), p.z);

        /// The nearest place on a street or on the square's edge.
        public struct Spot { public float far; public Vector3 on, ahead; public int street, point; }

        public Spot Nearest(Vector3 p, int but = -2)
        {
            var out_ = Flat(p - mid);
            var way = out_.sqrMagnitude > 0.01f ? out_.normalized : Vector3.forward;
            var best = new Spot { far = Mathf.Max(0f, out_.magnitude - Ring), on = On(mid + way * Ring), ahead = Vector3.Cross(Vector3.up, way), street = -1 };
            if (but == -1) best.far = float.MaxValue;
            for (int s = 0; s < all.Count; s++)
            {
                if (s == but) continue;
                var w = all[s].way;
                for (int i = 0; i + 1 < w.Length; i++)
                {
                    Vector3 d = Flat(w[i + 1] - w[i]), q = Flat(p - w[i]);
                    float t = Mathf.Clamp01(Vector3.Dot(q, d) / Mathf.Max(1e-4f, d.sqrMagnitude)), far = (q - d * t).magnitude;
                    if (far < best.far) best = new Spot { far = far, on = Vector3.Lerp(w[i], w[i + 1], t), ahead = d.normalized, street = s, point = t < 0.5f ? i : i + 1 };
                }
            }
            return best;
        }

        /// The street that comes about by pulling from here to there; null if nothing can be pulled out here.
        public Street Pull(Vector3 from, Vector3 to)
        {
            var start = Nearest(from);
            if (start.far > Catch) return null;
            var pull = Flat(to - start.on);
            if (pull.sqrMagnitude < 0.25f) return null;
            var s = new Street { from = start.street, at = start.point };
            Vector3 a, ahead;
            if (start.street < 0)
            {
                // (Pressed in the middle of the square it leaves toward the pointer.)
                var out_ = Flat(from - mid);
                if (out_.magnitude < Ring * 0.6f) out_ = Flat(to - mid);
                ahead = out_.sqrMagnitude > 0.01f ? out_.normalized : Vector3.forward;
                a = mid + ahead * (Square - 0.6f);
            }
            else
            {
                var w = all[start.street].way;
                a = start.on;
                bool end = Far(a, w[w.Length - 1]) < Half * 1.5f;
                var on = Flat(w[w.Length - 1] - w[w.Length - 2]).normalized;
                if (end && Vector3.Dot(on, pull.normalized) > 0.25f) (a, ahead, s.at) = (w[w.Length - 1], on, w.Length - 1);
                else { var side = Vector3.Cross(Vector3.up, start.ahead); ahead = side * (Vector3.Dot(side, pull) < 0f ? -1f : 1f); }
            }
            // It ends on what is there already.
            var stop = Nearest(to);
            if (stop.far < Catch && Far(stop.on, a) > Shortest && !(stop.street == start.street && stop.street >= 0 && Far(stop.on, a) < 12f)) to = stop.street < 0 ? mid + Flat(to - mid).normalized * (Square - 0.6f) : stop.on;
            pull = Flat(to - a);
            if (pull.magnitude > Longest) pull = pull.normalized * Longest;
            Vector3 b = a + pull, c = a + ahead * (pull.magnitude * 0.5f);
            // Points at even distances along the bend.
            Vector3 At(float t) => Vector3.Lerp(Vector3.Lerp(a, c, t), Vector3.Lerp(c, b, t), t);
            const int fine = 120;
            var along = new float[fine + 1];
            for (int i = 1; i <= fine; i++) along[i] = along[i - 1] + Far(At(i / (float)fine), At((i - 1) / (float)fine));
            int n = Mathf.Max(2, Mathf.RoundToInt(along[fine] / Step));
            s.way = new Vector3[n + 1];
            for (int i = 0, k = 0; i <= n; i++)
            {
                float want = along[fine] * i / n;
                while (k < fine - 1 && along[k + 1] < want) k++;
                s.way[i] = On(At((k + Mathf.Clamp01((want - along[k]) / Mathf.Max(1e-4f, along[k + 1] - along[k]))) / fine));
            }
            return s;
        }

        public static float Long(Street s) { float d = 0f; for (int i = 1; i < s.way.Length; i++) d += Far(s.way[i], s.way[i - 1]); return d; }

        /// Why it can't lie there; null: it can. reach: how far from the middle a city goes.
        public string Wrong(Street s, float reach)
        {
            if (Long(s) < Shortest) return "Pull it a little further.";
            var w = s.way;
            Vector3 first = Flat(w[1] - w[0]).normalized;
            if (Vector3.Dot(first, Flat(w[w.Length - 1] - w[0]).normalized) < 0.12f) return "That bend is too sharp.";
            int beside = 0;
            // (Out of the square they need some room between them.)
            if (s.from < 0) foreach (var o in all) if (o.from < 0 && Far(o.way[0], w[0]) < Half * 3.2f) return "There is a street already.";
            for (int i = 0; i < w.Length; i++)
            {
                var p = w[i];
                if (Far(p, mid) > reach) return "That is too far from the city.";
                if (isle.Depth(p.x, p.z) > -0.35f) return "Streets need dry land.";
                if (isle.Blocked(p, Half)) return "Something stands in the way.";
                int j = Mathf.Min(i + 3, w.Length - 1);
                if (j > i && Mathf.Abs(w[j].y - p.y) > 0.5f * Far(w[j], p)) return "It is too steep here.";
                var near = Nearest(p, s.from);
                if (i > 2 && i < w.Length - 3 && near.far < Half * 2.7f && Mathf.Abs(Vector3.Dot(near.ahead, Flat(w[i + 1] - p).normalized)) > 0.6f) beside++;
                // (Away from where it begins it may not lie on the street it comes from, either.)
                if (s.from >= 0 && i * Step > 7f && i < w.Length - 3 && Nearest(p).far < Half * 1.5f && Nearest(p).street == s.from) beside++;
            }
            return beside > 3 ? "There is a street already." : null;
        }

        /// Another street begins there.
        public bool Carries(int street) => all.Exists(s => s.from == street);

        /// Takes one away. (The others count anew what they come from.)
        public void Remove(int street)
        {
            all.RemoveAt(street);
            foreach (var s in all) if (s.from > street) s.from--;
        }

        /// The way back to the square from a place on a street: each point of the streets as (street, point).
        List<(int s, int p)> Back(int street, int point)
        {
            var way = new List<(int, int)>();
            // (Each comes from one that was there before it, so this ends.)
            for (int s = street, p = point; s >= 0; (s, p) = (all[s].from, all[s].at))
                for (int i = Mathf.Min(p, all[s].way.Length - 1); i >= 0; i--) way.Add((s, i));
            return way;
        }

        /// On foot along the streets from one place to another.
        public List<Vector3> Route(Vector3 from, Vector3 to)
        {
            Spot a = Nearest(from), b = Nearest(to);
            List<(int s, int p)> there = Back(a.street, a.point), back = Back(b.street, b.point);
            // (What both have in common needn't be walked twice.)
            bool same = false;
            while (there.Count > 1 && back.Count > 1 && there[there.Count - 1] == back[back.Count - 1]) { there.RemoveAt(there.Count - 1); back.RemoveAt(back.Count - 1); same = true; }
            var way = new List<Vector3> { from };
            foreach (var (s, p) in there) way.Add(all[s].way[p]);
            back.Reverse();
            Vector3 last = way[way.Count - 1], next = back.Count > 0 ? all[back[0].s].way[back[0].p] : to;
            // Over the square, but not through the fire.
            if (!same)
            {
                Vector3 d = Flat(next - last), q = Flat(mid - last);
                float t = Mathf.Clamp01(Vector3.Dot(q, d) / Mathf.Max(1e-4f, d.sqrMagnitude));
                var off = Flat(last + d * t - mid);
                if (off.magnitude < 3.4f && t > 0.05f && t < 0.95f) way.Add(On(mid + (off.magnitude > 0.1f ? off.normalized : Vector3.Cross(Vector3.up, d).normalized) * 4f));
            }
            foreach (var (s, p) in back) way.Add(all[s].way[p]);
            way.Add(to);
            return way;
        }

        // ---------- What they look like ----------

        static readonly Color Paved = new Color(0.62f, 0.55f, 0.47f), Edge = new Color(0.44f, 0.39f, 0.36f);
        const float Above = 0.16f;

        Vector3 Lay(Vector3 p, float up = Above) => new Vector3(p.x - mid.x, isle.Height(p.x, p.z) + up - mid.y, p.z - mid.z);

        Vector3 Side(Vector3[] w, int i) => Vector3.Cross(Vector3.up, Flat(w[Mathf.Min(i + 1, w.Length - 1)] - w[Mathf.Max(i - 1, 0)]).normalized);

        /// One street, seen from the middle of the city. bare: only its stones (while it is being pulled).
        public void Draw(Works w, Street s, int number, bool bare)
        {
            var under = Vector3.down * 500f;
            var way = s.way;
            // (A hair higher than the one it comes from, or the two would flicker.)
            float up = Above + (number % 5 + 1) * 0.004f;
            w.Of(Craft.Kind.Stone, Paved);
            void Four(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { w.Flat(under, a, b, c); w.Flat(under, a, c, d); }
            for (int i = 0; i + 1 < way.Length; i++)
            {
                Vector3 p = way[i], q = way[i + 1], r = Side(way, i) * Half, t = Side(way, i + 1) * Half;
                Four(Lay(p - r, up), Lay(q - t, up), Lay(q, up), Lay(p, up));
                Four(Lay(p, up), Lay(q, up), Lay(q + t, up), Lay(p + r, up));
            }
            // A round end.
            var end = way[way.Length - 1];
            var side = Side(way, way.Length - 1) * Half;
            for (int k = 0; k < 6; k++) w.Flat(under, Lay(end, up), Lay(end + Quaternion.Euler(0f, -k * 30f, 0f) * side, up), Lay(end + Quaternion.Euler(0f, -k * 30f - 30f, 0f) * side, up));
            if (bare) return;
            // Kerbs, where no other street comes in.
            w.Of(Craft.Kind.Stone, Edge);
            foreach (float e in new[] { -1f, 1f })
                for (int i = 0; i + 1 < way.Length; i++)
                {
                    Vector3 r = Side(way, i) * e, t = Side(way, i + 1) * e, a = way[i] + r * Half, b = way[i + 1] + t * Half;
                    if (!Free((a + b) * 0.5f, number)) continue;
                    Four(Lay(a, up + 0.11f), Lay(b, up + 0.11f), Lay(b + t * 0.24f, up + 0.11f), Lay(a + r * 0.24f, up + 0.11f));
                    w.Flat(Lay(b + t * 0.1f, 0f), Lay(a, up - 0.05f), Lay(b, up - 0.05f), Lay(b, up + 0.11f), Lay(a, up + 0.11f));
                    w.Flat(Lay(a, 0f), Lay(a + r * 0.24f, -0.4f), Lay(b + t * 0.24f, -0.4f), Lay(b + t * 0.24f, up + 0.11f), Lay(a + r * 0.24f, up + 0.11f));
                }
        }

        /// No other street (nor the square) is there.
        bool Free(Vector3 p, int but)
        {
            if (Far(p, mid) < Square) return false;
            for (int s = 0; s < all.Count; s++)
            {
                if (s == but) continue;
                foreach (var q in all[s].way) if (Far(p, q) < Half + 0.1f) return false;
            }
            return true;
        }

        /// The square and all the streets with their lanterns; where the lanterns are goes into lamps.
        public Works DrawAll(CityBuildings.Colours c, List<Vector3> lamps)
        {
            lamps.Clear();
            var w = new Works();
            var under = Vector3.down * 500f;
            w.Of(Craft.Kind.Stone, Paved);
            const int round = 44, rings = 7;
            Vector3 P(float r, int i) { float a = i * 2f * Mathf.PI / round; return Lay(mid + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r)); }
            for (int j = 0; j < rings; j++)
            {
                float r0 = Square * j / rings, r1 = Square * (j + 1) / rings;
                // (Every other ring is laid with darker stones.)
                w.Of(Craft.Kind.Stone, j % 3 == 1 ? Color.Lerp(Paved, Edge, 0.45f) : j == 5 ? Color.Lerp(Paved, c.main, 0.22f) : Paved);
                for (int i = 0; i < round; i++) { if (j > 0) w.Flat(under, P(r0, i), P(r1, i), P(r0, i + 1)); w.Flat(under, P(r1, i), P(r1, i + 1), P(r0, i + 1)); }
            }
            for (int s = 0; s < all.Count; s++) Draw(w, all[s], s, false);
            // A lantern every few steps, now on one side and now on the other.
            for (int s = 0; s < all.Count; s++)
            {
                var way = all[s].way;
                for (int i = 4, k = 0; i < way.Length; i += 8, k++)
                {
                    var p = way[i] + Side(way, i) * ((Half + 0.45f) * (k % 2 == 0 ? 1f : -1f));
                    if (!Free(p, s)) continue;
                    CityBuildings.Lantern(w, Lay(p, -0.1f), 2.1f, c.second);
                    lamps.Add(On(p) + Vector3.up * 2.4f);
                }
            }
            for (int k = 0; k < 6; k++)
            {
                float a = (k * 60f + 30f) * Mathf.Deg2Rad;
                var p = mid + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (Square - 0.9f);
                if (all.Exists(s => Far(s.way[0], p) < 2.8f || Far(s.way[s.way.Length - 1], p) < 2.8f)) continue;
                CityBuildings.Lantern(w, Lay(p, -0.1f), 2.3f, c.second);
                lamps.Add(On(p) + Vector3.up * 2.6f);
            }
            return w;
        }
    }
}

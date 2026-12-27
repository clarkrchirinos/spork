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
        /// So many of them were there before (in a city you have won): they and the square are drawn already, and stay.
        public int given;
        public readonly Vector3 mid;
        readonly IslandCopy isle;
        /// How far the square reaches, and the colours of the stones and kerbs, where others have built.
        public float rim = Square;
        public Color paved = Paved, edge = Edge;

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

        static readonly Color Paved = new Color(0.8f, 0.7f, 0.58f), Dark = new Color(0.52f, 0.45f, 0.42f), Edge = new Color(0.72f, 0.66f, 0.6f);
        const float Above = 0.16f;

        /// A place on the land, seen from the middle of the city.
        public Vector3 Lay(Vector3 p, float up = Above) => new Vector3(p.x - mid.x, isle.Height(p.x, p.z) + up - mid.y, p.z - mid.z);

        public static Vector3 Side(Vector3[] w, int i) => Vector3.Cross(Vector3.up, Flat(w[Mathf.Min(i + 1, w.Length - 1)] - w[Mathf.Max(i - 1, 0)]).normalized);

        /// One street, seen from the middle of the city. bare: only its stones (while it is being pulled).
        public void Draw(Works w, Street s, int number, bool bare)
        {
            var under = Vector3.down * 500f;
            var way = s.way;
            // (A hair higher than the one it comes from, or the two would flicker.)
            float up = Above + (number % 5 + 1) * 0.004f;
            w.Of(Works.Cobbles, paved);
            void Four(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { w.Flat(under, a, b, c); w.Flat(under, a, c, d); }
            var on = new Vector2[3];
            // (Rows of stones lie across the street, wherever it goes.)
            void Laid(Vector3 a, Vector3 b, Vector3 c, Vector2 p, Vector2 q, Vector2 r) { (on[0], on[1], on[2]) = (p, q, r); w.laid = on; w.Flat(under, a, b, c); w.laid = null; }
            float gone = 0f;
            for (int i = 0; i + 1 < way.Length; i++)
            {
                Vector3 p = way[i], q = way[i + 1], r = Side(way, i) * Half, t = Side(way, i + 1) * Half;
                float next = gone + Far(p, q);
                foreach (float e in new[] { -1f, 1f })
                {
                    Vector3 a = Lay(p, up), b = Lay(q, up), c = Lay(q + t * e, up), d = Lay(p + r * e, up);
                    Laid(a, b, c, new Vector2(0f, gone), new Vector2(0f, next), new Vector2(Half * e, next));
                    Laid(a, c, d, new Vector2(0f, gone), new Vector2(Half * e, next), new Vector2(Half * e, gone));
                }
                gone = next;
            }
            // A round end.
            var end = way[way.Length - 1];
            var side = Side(way, way.Length - 1) * Half;
            for (int k = 0; k < 6; k++)
            {
                Vector2 Round(int i) => new Vector2(Mathf.Cos(i * Mathf.PI / 6f) * Half, gone + Mathf.Sin(i * Mathf.PI / 6f) * Half);
                Laid(Lay(end, up), Lay(end + Quaternion.Euler(0f, -k * 30f, 0f) * side, up), Lay(end + Quaternion.Euler(0f, -k * 30f - 30f, 0f) * side, up), new Vector2(0f, gone), Round(k), Round(k + 1));
            }
            if (bare) return;
            // Kerbs, where no other street comes in.
            w.Of(Craft.Kind.Stone, edge);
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
        public bool Free(Vector3 p, int but = -2)
        {
            if (Far(p, mid) < rim) return false;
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
            const int round = 48, rings = 11;
            Vector3 P(float r, int i) { float a = i * 2f * Mathf.PI / round; return Lay(mid + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r)); }
            var on = new Vector2[3];
            for (int j = given > 0 ? rings : 0; j < rings; j++)
            {
                float r0 = Square * j / rings, r1 = Square * (j + 1) / rings;
                // (A whole number of stones goes round each ring.)
                float each = Mathf.Max(6f, Mathf.Round(Mathf.PI * (r0 + r1) / Works.StoneWide)) * Works.StoneWide / round;
                for (int i = 0; i < round; i++)
                {
                    // Dark round the fire; then a wheel of light and dark stones, between two rings in the colour of the city.
                    bool ray = i / 3 % 2 == 0;
                    w.Of(Works.Cobbles, j < 2 ? Dark : j == 3 || j == 8 ? Color.Lerp(Paved, c.main, 0.55f) : j > 3 && j < 8 ? ray ? Paved : Color.Lerp(Paved, Dark, 0.55f) : j == rings - 1 ? Dark : Paved);
                    void Laid(Vector3 a, Vector3 b, Vector3 d, Vector2 p, Vector2 q, Vector2 r) { (on[0], on[1], on[2]) = (p, q, r); w.laid = on; w.Flat(under, a, b, d); w.laid = null; }
                    Vector2 In(int k) => new Vector2(each * k, r0);
                    Vector2 Out(int k) => new Vector2(each * k, r1);
                    if (j > 0) Laid(P(r0, i), P(r1, i), P(r0, i + 1), In(i), Out(i), In(i + 1));
                    Laid(P(r1, i), P(r1, i + 1), P(r0, i + 1), Out(i), Out(i + 1), In(i + 1));
                }
            }
            for (int s = given; s < all.Count; s++) Draw(w, all[s], s, false);
            // A lantern every few steps, now on one side and now on the other.
            for (int s = given; s < all.Count; s++)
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
            for (int k = given > 0 ? 6 : 0; k < 6; k++)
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

using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Some of a city's people, out and about: from one door along the streets to another, a little rest, and on again.
    public class Townsfolk : MonoBehaviour
    {
        /// The most there are, how many come with each home, how tall they are at most, how fast they walk, and from how far off they are still drawn.
        public const int Most = 14, EachHome = 2;
        public const float Tall = 1.5f, Pace = 1.7f, Whole = 34f, Seen = 230f;

        public class One
        {
            public CreatureBody body;
            public FarBody far;
            public Vector3 at;
            public float yaw, rest;
            public List<Vector3> way;
            public int next;
        }
        public readonly List<One> all = new List<One>();
        /// The city they live in; or one that others have built: its streets, and its houses.
        City city;
        Streets streets;
        List<Vector3> houses;
        Vector3 mid;
        CreatureDesign design;
        System.Func<float, float, float> ground;
        System.Random dice;
        float clock;

        public static Townsfolk Make(City c, CreatureDesign who, System.Func<float, float, float> ground)
        {
            var t = new GameObject("Townsfolk").AddComponent<Townsfolk>();
            (t.city, t.design, t.ground) = (c, who, ground);
            t.dice = new System.Random(c.isle.map);
            return t;
        }

        /// The people of somebody else's city.
        public static Townsfolk Of(PretendWorld.City c, IslandCopy isle, CreatureDesign who, System.Func<float, float, float> ground)
        {
            var t = new GameObject("People of " + c.called).AddComponent<Townsfolk>();
            (t.design, t.ground, t.houses, t.mid) = (who, ground, c.houses, c.at);
            t.streets = new Streets(c.at, isle);
            foreach (var w in c.ways) t.streets.all.Add(new Streets.Street { way = w });
            t.dice = new System.Random(c.index);
            return t;
        }

        /// They look like those who built the city (in one of yours it is your own people who walk about).
        public bool model => city == null;
        const int MostThere = 9;
        int Wanted => city == null ? Mathf.Min(MostThere, 2 + houses.Count / 3) : Mathf.Min(Most, EachHome * (city.Count(CityKind.Hut) + city.Count(CityKind.Home, true)));
        Streets Streets_ => city != null ? city.streets : streets;

        float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();

        /// Somewhere to go: the door of a building, or a place at the fire.
        Vector3 Somewhere()
        {
            float a = R(0f, 6.283f);
            if (city == null)
            {
                // (Beside the street, before one of the houses.)
                if (houses.Count == 0 || streets.all.Count == 0 || dice.Next(4) == 0) return streets.On(mid + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * R(5.6f, 8.5f));
                var h = houses[dice.Next(houses.Count)];
                var near = streets.Nearest(h);
                return streets.On(Vector3.MoveTowards(near.on, h, 1.2f));
            }
            var b = city.buildings.Count > 0 && dice.Next(4) > 0 ? city.buildings[dice.Next(city.buildings.Count)] : null;
            if (b != null && b.Done) return city.streets.On(b.Door);
            return city.streets.On(city.at + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * R(3.2f, 8.5f));
        }

        void Add()
        {
            var go = new GameObject("citizen");
            go.transform.SetParent(transform, false);
            var o = new One { body = go.AddComponent<CreatureBody>(), at = Somewhere(), yaw = R(0f, 360f), rest = R(0f, 5f) };
            CellAssets.shareTints = true;
            try { o.body.Build(design); }
            finally { CellAssets.shareTints = false; }
            go.transform.localScale = Vector3.one * Mathf.Min(1f, Tall / Mathf.Max(0.2f, o.body.Height));
            o.far = go.AddComponent<FarBody>();
            o.far.Init(o.body);
            o.body.groundAt = p => ground(p.x, p.z);
            all.Add(o);
        }

        /// The streets have changed: they look where they are going anew.
        public void Lost() { foreach (var o in all) { o.way = null; o.rest = Mathf.Min(o.rest, 1f); } }

        public void Step(float dt, Vector3 eye)
        {
            clock += dt;
            // (One at a time, so that nothing stutters.)
            if (all.Count < Wanted) Add();
            while (all.Count > Wanted) { CellAssets.Kill(all[all.Count - 1].body.gameObject); all.RemoveAt(all.Count - 1); }
            for (int i = 0; i < all.Count; i++)
            {
                var o = all[i];
                float pace = 0f;
                if (o.way == null)
                {
                    if ((o.rest -= dt) <= 0f) { o.way = Streets_.Route(o.at, Somewhere()); o.next = 1; }
                }
                else
                {
                    var to = Vector3.ProjectOnPlane(o.way[o.next] - o.at, Vector3.up);
                    float step = Pace * dt;
                    if (to.magnitude <= step + 0.05f) { if (++o.next >= o.way.Count) { o.way = null; o.rest = R(2f, 9f); } }
                    else
                    {
                        o.at += to.normalized * step;
                        o.yaw = Mathf.MoveTowardsAngle(o.yaw, Quaternion.LookRotation(to).eulerAngles.y, 260f * dt);
                        pace = Pace;
                    }
                }
                o.at.y = ground(o.at.x, o.at.z) + 0.14f;
                float off = (o.at - eye).magnitude;
                var go = o.body.gameObject;
                if (go.activeSelf != off < Seen) go.SetActive(off < Seen);
                if (off >= Seen) continue;
                o.far.Show(off < (o.far.Near ? Whole * 1.1f : Whole));
                o.body.transform.SetPositionAndRotation(o.at, Quaternion.Euler(0f, o.yaw, 0f));
                o.body.Tick(dt, pace / o.body.transform.localScale.x);
                if (o.far.Near) o.body.Animate(clock + i * 7f); else o.far.Pose();
            }
        }
    }
}

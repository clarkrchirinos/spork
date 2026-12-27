using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Where the great ship is built, once the whole sea is yours: a platform on piles in the shallows near a harbour, with a scaffold.
    /// The twelve peoples come one after the other and each brings a piece; then you put the ship together, and it is built there.
    /// (Seen from it, the sea is to the right, the land to the left, and the ship lies along the shore.)
    public class Shipyard : MonoBehaviour
    {
        public const float HalfWide = 8f, HalfLong = 13f, Over = 1.35f;
        /// How long the platform takes to be built, how long the ship does, and how often the next one brings something.
        public const float Laying = 7f, Building = 24f, Every = 5f;
        const float Sailing = 7f, Landed = 2.6f, From = 78f, PostX = 6.3f;

        ModernWarGame game;
        ModernSave M => game.data.modern;
        /// Only for the ending, when there is no real one: it belongs to no saved game.
        public bool pretend { get; private set; }
        public VehicleBody ship { get; private set; }
        /// The four pieces of the scaffold. They fall outwards when the ship is let go.
        public readonly Transform[] scaffold = new Transform[4];
        readonly Transform[] parcels = new Transform[12];
        readonly List<Mesh> made = new List<Mesh>();
        readonly List<Vector3> sizes = new List<Vector3>();
        Growth floor;
        float laid = 1f, next = 2f, clock, shown = -1f;
        string shipIs = "";

        class Guest { public Transform raft, parcel; public CreatureBody body; public int number; public float t; public Vector3 berth, from; public bool gave; }
        readonly List<Guest> guests = new List<Guest>();
        public int Guests => guests.Count;

        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static float Smooth(float k) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));
        public Vector3 Sea => transform.right;
        public Vector3 Along => transform.forward;
        /// The middle of the ship.
        public Vector3 Middle => transform.position + Vector3.up * 3.5f;

        /// How many of the twelve pieces are here; and whether the ship stands there, finished.
        public int Here => DesignParts.Brought.Count(M.parts.Contains);
        public bool Gathered => Here == DesignParts.Brought.Length;
        public bool Ready => pretend || M.designed && M.built >= 1f;

        // ---------- Where ----------

        /// A harbour in a city of yours: the first city's, if it has one.
        public static (City city, City.Building harbour) Harbour(ModernWarGame g)
        {
            foreach (var c in g.cities) if (c.owner == 0) { var b = c.buildings.Find(x => x.kind == CityKind.Harbour && x.Done); if (b != null) return (c, b); }
            return (null, null);
        }

        /// The best place for it on the shore near there. harbour: null: near the city.
        public static bool Find(ModernWarGame g, City c, City.Building harbour, out Vector3 at, out float yaw)
        {
            var w = g.world;
            var isle = c.isle;
            var mid = harbour != null ? harbour.at : isle.coast.OrderBy(p => (p - c.at).sqrMagnitude).First();
            var jetty = harbour != null ? mid - Quaternion.Euler(0f, harbour.yaw, 0f) * Vector3.forward * 16f : mid;
            (at, yaw) = (mid, 0f);
            int n = isle.coast.Length;
            // (First as it should be; if the shore has no such place, further off.)
            foreach (float far in new[] { 95f, 400f })
            {
                float best = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    var shore = isle.coast[i];
                    float d = Vector3.ProjectOnPlane(shore - mid, Vector3.up).magnitude;
                    if (d > far) continue;
                    var along = Vector3.ProjectOnPlane(isle.coast[(i + 5) % n] - isle.coast[(i + n - 5) % n], Vector3.up).normalized;
                    if (along == Vector3.zero) continue;
                    var sea = Vector3.Cross(Vector3.up, along);
                    if (w.Height(shore.x + sea.x * 5f, shore.z + sea.z * 5f) > w.Height(shore.x - sea.x * 5f, shore.z - sea.z * 5f)) (sea, along) = (-sea, -along);
                    foreach (float off in new[] { 11f, 14f, 18f, 23f })
                    {
                        var p = shore + sea * off;
                        float score = Mathf.Abs(d - 32f) + off * 1.5f;
                        if (score >= best) break;
                        if (harbour != null && (Beside(p, mid, jetty) < HalfLong + 7f || Beside(p, mid, mid - (jetty - mid) * 0.4f) < HalfLong + 7f)) continue;
                        bool wet = true;
                        for (int a = -3; a <= 3 && wet; a++) for (int b = -2; b <= 2 && wet; b++) { var q = p + along * (a / 3f * (HalfLong + 1f)) + sea * (b / 2f * (HalfWide + 1f)); wet = w.Depth(q.x, q.z) > 0.15f && isle.Height(q.x, q.z) < Island.SeaY; }
                        if (!wet || w.Depth(p.x, p.z) > 16f) continue;
                        if (c.buildings.Exists(b => Vector3.ProjectOnPlane(b.at - p, Vector3.up).magnitude < HalfLong + b.Info.radius)) continue;
                        // Everybody needs a place on the beach before it, and boats have to get there.
                        for (int k = 0; k < 9; k++)
                        {
                            var q = shore + along * (k % 3 - 1) * 8f - sea * (2.5f + k / 3 * 3f);
                            float h = w.Height(q.x, q.z);
                            if (h < 0.1f || h > 4.5f || w.Blocked(q, 1f)) score += 7f;
                        }
                        for (float k = 12f; k < 80f; k += 8f) { var q = p + sea * k; if (w.Height(q.x, q.z) > -0.6f) score += 12f; }
                        if (score >= best) continue;
                        (best, at, yaw) = (score, p, Quaternion.LookRotation(along).eulerAngles.y);
                        break;
                    }
                }
                if (best < float.MaxValue) { at.y = Island.SeaY + Over; return true; }
            }
            return false;
        }

        static float Beside(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 d = new Vector2(b.x - a.x, b.z - a.z), q = new Vector2(p.x - a.x, p.z - a.z);
            return (q - d * Mathf.Clamp01(Vector2.Dot(q, d) / Mathf.Max(0.01f, d.sqrMagnitude))).magnitude;
        }

        // ---------- Building it ----------

        /// The yard of this game, if there is one or it is time for it.
        public static Shipyard Of(ModernWarGame g)
        {
            var m = g.data.modern;
            bool fresh = !m.yard;
            if (fresh)
            {
                var (city, harbour) = Harbour(g);
                if (harbour == null || !Find(g, city, harbour, out var at, out float yaw)) return null;
                (m.yard, m.yardAt, m.yardYaw) = (true, at - g.world.Yours.at, yaw);
            }
            return Make(g, m.yardAt + g.world.Yours.at, m.yardYaw, fresh, false);
        }

        /// One with a finished ship, for whoever only wants to see the ending.
        public static Shipyard Pretend(ModernWarGame g)
        {
            var (city, harbour) = Harbour(g);
            if (!Find(g, city ?? g.city, harbour, out var at, out float yaw)) { at = g.city.at + Vector3.right * 30f; at.y = g.world.Top(at.x, at.z) + Over; }
            return Make(g, at, yaw, false, true);
        }

        static Shipyard Make(ModernWarGame g, Vector3 at, float yaw, bool fresh, bool pretend)
        {
            var y = new GameObject("Shipyard").AddComponent<Shipyard>();
            y.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            (y.game, y.pretend, y.laid) = (g, pretend, fresh ? 0f : 1f);
            y.Draw();
            y.ship = new GameObject("the great ship").AddComponent<VehicleBody>();
            y.ship.transform.SetParent(y.transform, false);
            y.ship.gameObject.SetActive(false);
            if (!pretend) g.fleet.ways.Sea.Settle(y.Round(), System.Array.Empty<Vector3>());
            y.Step(0f);
            return y;
        }

        /// What boats have to sail round.
        IEnumerable<Vector3> Round()
        {
            for (int i = -1; i <= 1; i++) { var p = transform.position + Along * i * 7f; yield return new Vector3(p.x, 8.5f, p.z); }
        }

        void Draw()
        {
            Color wood = new Color(0.45f, 0.3f, 0.19f), pale = new Color(0.7f, 0.53f, 0.35f), rope = new Color(0.78f, 0.68f, 0.5f), brass = new Color(0.9f, 0.68f, 0.26f), main = game.Colour;
            float Ground(float x, float z) { var p = transform.TransformPoint(x, 0f, z); return game.world.Height(p.x, p.z) - transform.position.y; }
            var w = new Works();
            for (int i = -3; i <= 3; i++)
                foreach (float x in new[] { -HalfWide + 0.5f, 0f, HalfWide - 0.5f })
                {
                    float z = i * (HalfLong - 0.7f) / 3f, low = Mathf.Max(Ground(x, z), -18f) - 0.8f;
                    w.Of(Craft.Kind.Wood, wood).Round(V(x, low, z), 8, (0f, 0.3f), (-0.1f - low, 0.25f));
                }
            foreach (float x in new[] { -HalfWide + 0.5f, 0f, HalfWide - 0.5f }) w.Of(Craft.Kind.Wood, wood).Box(V(x, -0.42f, 0f), 0.4f, 0.32f, HalfLong * 2f - 0.6f);
            const int boards = 44;
            for (int i = 0; i < boards; i++)
            {
                float z = (i + 0.5f) / boards * 2f - 1f, short_ = Mathf.Max(0f, Mathf.Abs(z) - 0.86f) * 12f;
                w.Of(Craft.Kind.Wood, Color.Lerp(pale, wood, 0.12f * (i * 7 % 4))).Box(V((i * 37 % 5 - 2) * 0.05f, -0.1f, z * HalfLong), HalfWide * 2f - short_, 0.13f, HalfLong * 2f / boards - 0.05f);
            }
            // Bollards with rope round the edge.
            var posts = new List<Vector3>();
            for (int i = 0; i <= 5; i++) posts.Add(V(HalfWide - 0.35f, 0f, Mathf.Lerp(-10.5f, 10.5f, i / 5f)));
            foreach (var p in posts)
            {
                w.Of(Craft.Kind.Wood, wood).Round(p, 8, (0f, 0.2f), (0.85f, 0.17f));
                w.Of(Craft.Kind.Iron, brass).Ball(p + V(0f, 0.92f, 0f), Vector3.one * 0.2f, 10, 7);
            }
            // The blocks the ship lies on.
            foreach (float z in new[] { -4.6f, 0f, 4.6f })
            {
                w.Of(Craft.Kind.Wood, wood).Box(V(0f, 0f, z), 3.4f, 0.55f, 0.8f);
                foreach (float s in new[] { -1f, 1f }) w.Of(Craft.Kind.Wood, pale).Rod(V(s * 1.6f, 0.3f, z), V(s * 2.5f, 2.1f, z), 0.2f, 0.16f);
            }
            // A gangway to the shore.
            float end = HalfWide;
            while (end < 34f && Ground(-end, 0f) < -Over + 0.25f) end += 0.5f;
            end += 1.4f;
            float foot = Ground(-end, 0f) + 0.12f;
            int steps = Mathf.Max(3, Mathf.RoundToInt((end - HalfWide) / 0.5f));
            for (int i = 0; i < steps; i++)
            {
                float k = (i + 0.5f) / steps;
                var p = V(-Mathf.Lerp(HalfWide, end, k), Mathf.Lerp(-0.1f, foot - 0.12f, k * k), 0f);
                w.Of(Craft.Kind.Wood, Color.Lerp(pale, wood, 0.12f * (i * 7 % 4))).Box(p, 0.46f, 0.12f, 2.4f);
                if (i % 5 == 2) foreach (float z in new[] { -1.2f, 1.2f }) { float low = Ground(p.x, z) - 0.6f; w.Of(Craft.Kind.Wood, wood).Round(V(p.x, low, z), 7, (0f, 0.15f), (p.y + 1f - low, 0.12f)); }
            }
            // Two flags of your colour where it begins.
            foreach (float z in new[] { -2f, 2f })
            {
                var p = V(-HalfWide + 0.5f, 0f, z);
                w.Of(Craft.Kind.Wood, wood).Round(p, 7, (0f, 0.1f), (4.6f, 0.06f));
                w.Of(Craft.Kind.Iron, brass).Ball(p + V(0f, 4.7f, 0f), Vector3.one * 0.14f, 9, 6);
                w.Of(Craft.Kind.Cloth, main).Cloth(8, x => (p + V(-0.08f - x * 0.15f, 3f + 0.35f * x, x * 1.7f * Mathf.Sign(z)), p + V(-0.08f - x * 0.1f, 4.45f - 0.35f * x, x * 1.7f * Mathf.Sign(z))), 0.09f);
            }
            floor = w.Grow("shipyard");
            made.Add(floor.mesh);
            Show("platform", floor.mesh);
            floor.Show(laid);

            // The scaffold: four pieces, each turned about its foot when it falls.
            for (int k = 0; k < 4; k++)
            {
                float side = k < 2 ? 1f : -1f;
                var s = new Works();
                float[] at = { 0f, 3.6f, 7.2f };
                foreach (float z in at)
                    foreach (float x in new[] { 0f, 1.1f }) s.Of(Craft.Kind.Wood, wood).Rod(V(x * side, 0f, z), V(x * side, x > 0f ? 5.3f : 8.4f, z), 0.13f, 0.1f);
                foreach (float y in new[] { 2.5f, 5f })
                {
                    for (int i = 0; i < 3; i++) s.Of(Craft.Kind.Wood, Color.Lerp(pale, wood, i * 0.15f)).Box(V((0.2f + i * 0.38f) * side, y, 3.6f), 0.34f, 0.1f, 8f);
                    s.Of(Craft.Kind.Wood, wood).Rod(V(1.15f * side, y + 0.95f, -0.3f), V(1.15f * side, y + 0.95f, 7.5f), 0.06f);
                }
                s.Of(Craft.Kind.Wood, wood).Rod(V(0f, 7.6f, -0.4f), V(0f, 7.6f, 7.6f), 0.09f);
                s.Rod(V(0f, 0.3f, 0f), V(0f, 5f, 3.6f), 0.07f);
                s.Rod(V(0f, 0.3f, 7.2f), V(0f, 5f, 3.6f), 0.07f);
                // A ladder, and rope where the poles are tied.
                foreach (float z in new[] { 1.4f, 2f }) s.Rod(V(1.5f * side, 0f, z), V(1.05f * side, 5.6f, z), 0.05f);
                for (int i = 1; i < 11; i++) { float y = i * 0.5f; float x = Mathf.Lerp(1.5f, 1.05f, y / 5.6f) * side; s.Rod(V(x, y, 1.4f), V(x, y, 2f), 0.035f, -1f, 5); }
                foreach (float z in at) foreach (float y in new[] { 2.45f, 4.95f, 7.6f }) s.Of(Craft.Kind.Cloth, rope).Round(V(0f, y - 0.14f, z), 8, (0f, 0.15f), (0.28f, 0.15f));
                s.Of(Craft.Kind.Cloth, k % 2 == 0 ? main : Color.Lerp(main, Color.white, 0.6f)).Cloth(6, x => (V(0f, 5.5f + 0.1f * x, 3.7f + x * 1.5f), V(0f, 6.6f - 0.4f * x, 3.7f + x * 1.5f)), 0.06f);
                var mesh = s.Build("scaffold");
                made.Add(mesh);
                scaffold[k] = Show("scaffold " + k, mesh);
                scaffold[k].localPosition = V(PostX * side, 0f, k % 2 == 0 ? 0.9f : -8.1f);
            }

            // What the twelve bring, each in cloth of its colour with a ribbon.
            for (int i = 0; i < parcels.Length; i++)
            {
                parcels[i] = Parcel(transform, i);
                parcels[i].localPosition = Spot(i);
                parcels[i].localRotation = Quaternion.Euler(0f, i * 53 % 30 - 15f, 0f);
            }
        }

        static Vector3 Spot(int i) => V(-HalfWide + 0.9f, 0f, (i < 6 ? -11.6f : 3f) + i % 6 * 1.7f);

        Transform Parcel(Transform under, int i)
        {
            var c = game.pretend.ColourOf(game.civs.all[i].id);
            var w = new Works();
            float a = 0.95f + i * 5 % 4 * 0.13f, b = 0.8f + i * 7 % 3 * 0.2f;
            if (i % 3 == 1)
            {
                w.Of(Craft.Kind.Cloth, c).Round(Vector3.zero, 14, (0f, 0.4f), (0.1f, 0.6f), (b * 0.6f, 0.66f), (b, 0.4f), (b + 0.12f, 0.16f), (b + 0.4f, 0.32f), (b + 0.42f, 0f));
                w.Of(Craft.Kind.Cloth, Color.white).Round(V(0f, b + 0.06f, 0f), 12, (0f, 0.2f), (0.1f, 0.2f));
            }
            else
            {
                w.Of(Craft.Kind.Wood, new Color(0.62f, 0.45f, 0.29f)).Box(Vector3.zero, a, b, a);
                w.Of(Craft.Kind.Cloth, c).Box(V(0f, 0.12f, 0f), a + 0.05f, b - 0.1f, a + 0.05f);
                w.Of(Craft.Kind.Cloth, Color.Lerp(c, Color.white, 0.75f)).Box(V(0f, 0.1f, 0f), a + 0.09f, b - 0.05f, 0.2f);
                w.Box(V(0f, 0.1f, 0f), 0.2f, b - 0.05f, a + 0.09f);
                foreach (float s in new[] { -1f, 1f }) w.Ball(V(s * 0.17f, b + 0.12f, 0f), V(0.17f, 0.1f, 0.1f), 9, 6);
            }
            var m = w.Build("parcel");
            made.Add(m);
            return Show("piece of the " + game.civs.all[i].Name, m, under);
        }

        Transform Show(string what, Mesh mesh, Transform under = null)
        {
            var go = new GameObject(what);
            go.transform.SetParent(under != null ? under : transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Cell.Sea.Look("Works");
            return go.transform;
        }

        // ---------- Every moment ----------

        public void Step(float dt)
        {
            clock += dt;
            if (laid < 1f)
            {
                laid = Mathf.Min(1f, laid + dt / Laying);
                if (floor.Show(laid) && Random.value < 0.35f) game.sounds.Part(transform.position);
                if (laid >= 1f) game.sounds.Done(transform.position);
            }
            for (int k = 0; k < 4; k++) scaffold[k].localScale = V(1f, Mathf.Max(0.001f, Smooth(laid * 4f - 3f)), 1f);
            int here = pretend ? 12 : Here;
            if (!pretend) Visitors(dt, here);
            float built = pretend ? 1f : M.built;
            var design = M.ships.Count > 0 ? M.ships[0] : null;
            if (pretend && (design == null || design.Missing() != null)) design = Design.ShipStarter(game.Colour);
            bool stands = design != null && (pretend || M.designed);
            if (ship.gameObject.activeSelf != stands) ship.gameObject.SetActive(stands);
            if (stands)
            {
                string now = JsonUtility.ToJson(design);
                if (now != shipIs) { shipIs = now; Put(design); shown = -1f; }
                if (built < 1f && laid >= 1f)
                {
                    float was = built;
                    M.built = built = Mathf.Min(1f, built + dt / Building);
                    if (Mathf.FloorToInt(was * 16f) != Mathf.FloorToInt(built * 16f)) { game.sounds.Part(Middle); Dust(); }
                    if (built >= 1f)
                    {
                        game.sounds.War("Cheer", Middle, 0.5f, 1f);
                        game.hud.events.Add($"The <b>{design.name}</b> is finished!" + (M.ended ? "" : " Press <b>Lift off!</b> when you are ready."), 20f, false, transform.position);
                        game.autoSave.Soon();
                    }
                }
                if (built != shown) Rise(shown = built);
            }
            // (What is in the parcels goes into the ship, one after the other.)
            for (int i = 0; i < parcels.Length; i++) { bool there = i < here && (!stands || built * 13f < i + 1f); if (parcels[i].gameObject.activeSelf != there) parcels[i].gameObject.SetActive(there); }
        }

        void Put(Design d)
        {
            ship.Build(d.Clone(), true);
            sizes.Clear();
            foreach (var (_, m) in ship.models) sizes.Add(m.localScale);
        }

        /// So much of the ship is there: first the hull, then one part after the other.
        void Rise(float k)
        {
            float hull = Smooth(k / 0.4f);
            ship.hull.localScale = V(1f, Mathf.Max(0.02f, hull), 1f);
            int n = ship.models.Count;
            for (int i = 0; i < n; i++)
            {
                float mine = Mathf.Clamp01((k - 0.4f) / 0.6f * n - i), big = mine >= 1f ? 1f : Smooth(mine) * (1f + 0.25f * Mathf.Sin(mine * Mathf.PI));
                var m = ship.models[i].model;
                if (m.gameObject.activeSelf != mine > 0f) m.gameObject.SetActive(mine > 0f);
                m.localScale = sizes[i] * Mathf.Max(0.01f, big);
            }
        }

        void Dust()
        {
            var puffs = game.look.puffs;
            for (int i = 0; i < 7; i++) puffs.Add(transform.TransformPoint(puffs.R(-4f, 4f), puffs.R(0.3f, 4f), puffs.R(-9f, 9f)), new Vector3(puffs.R(-1f, 1f), puffs.R(0.2f, 1f), puffs.R(-1f, 1f)), puffs.R(0.8f, 1.6f), 0.5f, 1.7f, new Color(0.86f, 0.78f, 0.66f, 0.4f));
        }

        /// One people after the other sails in, throws over its piece, waves, and sails home.
        void Visitors(float dt, int here)
        {
            if (laid >= 1f && here + guests.Count(g => !g.gave) < 12 && (next -= dt) <= 0f)
            {
                next = Every;
                Comes(here + guests.Count(g => !g.gave));
            }
            for (int i = guests.Count - 1; i >= 0; i--)
            {
                var g = guests[i];
                g.t += dt;
                float t = g.t, near = t < Sailing ? 1f - Mathf.Pow(1f - t / Sailing, 1.8f) : t < Sailing + Landed ? 1f : 1f - Mathf.Pow((t - Sailing - Landed) / Sailing, 1.8f);
                if (t >= Sailing * 2f + Landed) { CellAssets.Kill(g.raft.gameObject); guests.RemoveAt(i); continue; }
                bool home = t > Sailing + Landed;
                var p = Vector3.Lerp(g.from, g.berth, near);
                p.y = Island.SeaY + 0.12f + 0.07f * Mathf.Sin(clock * 1.9f + g.number);
                var ahead = Vector3.ProjectOnPlane(g.berth - g.from, Vector3.up);
                float turn = Smooth((t - Sailing - Landed + 0.8f) / 1.6f) * 180f;
                g.raft.SetPositionAndRotation(p, Quaternion.LookRotation(ahead) * Quaternion.Euler(1.5f * Mathf.Sin(clock * 1.4f), turn, 2f * Mathf.Sin(clock * 1.7f + 1f)));
                bool glad = !home && t > Sailing - 1.5f;
                g.body.armReach = glad ? 0.8f : 0f;
                g.body.bounce = glad ? 0.6f : 0f;
                g.body.lookAt = home ? (Vector3?)null : Middle;
                g.body.Tick(dt, 0f);
                g.body.Animate(clock + g.number * 3f);
                // Over it flies.
                float throwing = Mathf.Clamp01((t - Sailing - 0.4f) / 0.9f);
                if (!g.gave && throwing > 0f)
                {
                    var to = transform.TransformPoint(Spot(g.number));
                    var off = g.raft.TransformPoint(V(0f, 0.35f, 0.9f));
                    g.parcel.position = Vector3.Lerp(off, to, throwing) + Vector3.up * Mathf.Sin(throwing * Mathf.PI) * 6.5f;
                    if (throwing >= 1f) Gives(g);
                }
                var puffs = game.look.puffs;
                if ((t < Sailing * 0.8f || home) && puffs.R(0f, 1f) < dt * 7f) puffs.Add(p - g.raft.forward * 1.4f, Vector3.up * 0.2f, 1.6f, 0.35f, 1.2f, new Color(1f, 1f, 1f, 0.4f));
            }
        }

        void Comes(int number)
        {
            if (number >= 12) return;
            var c = game.civs.all[number];
            var colour = game.pretend.ColourOf(c.id);
            var g = new Guest { number = number, berth = transform.TransformPoint(HalfWide + 2.4f, 0f, (number % 3 - 1) * 8f) };
            // (From where there is open water.)
            float best = -1f;
            foreach (float turn in new[] { 0f, 25f, -25f, 50f, -50f, 70f, -70f })
            {
                var way = Quaternion.Euler(0f, turn + number % 2 * 8f, 0f) * Sea;
                float far = 6f;
                while (far < From) { var q = g.berth + way * far; if (game.world.Height(q.x, q.z) > Island.SeaY - 0.4f) break; far += 4f; }
                if (far > best + 5f) { best = far; g.from = g.berth + way * Mathf.Max(6f, far - 3f); }
            }
            g.raft = new GameObject("boat of the " + c.Name).transform;
            g.raft.SetParent(transform, true);
            StrangerHuts.Raft(g.raft, colour);
            g.parcel = Parcel(g.raft, number);
            g.parcel.localPosition = V(0f, 0.35f, 0.9f);
            var go = new GameObject("one of the " + c.Name);
            go.transform.SetParent(g.raft, false);
            g.body = go.AddComponent<CreatureBody>();
            CellAssets.shareTints = true;
            try { g.body.Build(game.pretend.CreatureOf(c.id)); }
            finally { CellAssets.shareTints = false; }
            go.transform.localScale = Vector3.one * Mathf.Min(1f, Townsfolk.Tall / Mathf.Max(0.2f, g.body.Height));
            go.transform.localPosition = V(0f, 0.3f, -0.5f);
            guests.Add(g);
        }

        void Gives(Guest g)
        {
            g.gave = true;
            g.parcel.gameObject.SetActive(false);
            string id = DesignParts.Brought[g.number];
            if (!M.parts.Contains(id)) M.parts.Add(id);
            game.sounds.Part(transform.position);
            game.hud.events.Add($"The {game.civs.all[g.number].Name} bring a piece for the great ship: <b>{DesignParts.Of(id).name}</b>.", 8f, false, transform.position);
            if (Gathered) game.hud.events.Add("All twelve pieces are here. Now <b>put your ship together</b>!", 24f, false, transform.position);
            game.autoSave.Soon();
        }

        // ---------- What can be done there ----------

        /// The button for it: what it says now (null: there is nothing to do), and whether the ship can be changed besides.
        public string Button => !Gathered || M.designed && M.built < 1f ? null : !M.designed ? "Build the ship" : M.ended ? "Lift off again" : "Lift off!";
        public bool Changes => Gathered && M.designed && M.built >= 1f;
        /// Are you looking at it?
        public bool InView => game.view.distance < 130f && Vector3.ProjectOnPlane(game.view.focus - transform.position, Vector3.up).sqrMagnitude < 45f * 45f;

        public void Act() { if (Button == null) return; if (M.designed) game.LiftOff(); else Design_(); }

        /// To the maker with it.
        public void Design_()
        {
            if (!Gathered || M.designed && M.built < 1f) return;
            if (M.ships.Count == 0) M.ships.Add(Design.ShipStarter(game.Colour));
            string before = M.designed ? JsonUtility.ToJson(M.ships[0]) : "";
            game.OpenShipMaker(() =>
            {
                game.view.LookAt(transform.position, 62f);
                var d = M.ships[0];
                if (d.Missing() is string need) { M.designed = false; M.built = 0f; game.hud.events.Add($"Your ship still needs {need}. Press <b>Build the ship</b> to go on.", 14f, false, transform.position); return; }
                string now = JsonUtility.ToJson(d);
                if (now == before) return;
                bool only = before != "" && JsonUtility.FromJson<Design>(before).body == d.body;
                (M.designed, M.built) = (true, only ? 0.4f : 0f);
                game.sounds.Begin(transform.position);
            });
        }

        /// Is that where the pointer is?
        public bool Under(Ray ray)
        {
            var at = transform.InverseTransformPoint(ray.origin);
            var way = transform.InverseTransformDirection(ray.direction);
            return new Bounds(V(0f, 4.5f, 0f), V(HalfWide * 2f, 9f, HalfLong * 2f)).IntersectRay(new Ray(at, way));
        }

        /// As it was before the ship flew.
        public void Back()
        {
            ship.transform.localPosition = Vector3.zero;
            ship.transform.localRotation = Quaternion.identity;
            ship.Burn(0f, 0f, 0f, game.cam);
            for (int k = 0; k < 4; k++) { scaffold[k].localRotation = Quaternion.identity; scaffold[k].gameObject.SetActive(true); }
        }

        void OnDestroy() { foreach (var m in made) if (m != null) CellAssets.Kill(m); }
    }
}

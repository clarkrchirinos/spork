using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// The boats (and the aircraft of the flying peoples) on their way over the real sea: settlers, traders, and those who go to attack
    /// somebody. They are only seen near something of yours.
    public class Travellers
    {
        class One { public Minds.Plan plan; public Vehicle boat; public List<Vector3> way; public float[] along; public float there; }
        readonly ModernWarGame game;
        readonly List<One> all = new List<One>();
        readonly List<Vehicle> boats = new List<Vehicle>();
        readonly Dictionary<int, Design> designs = new Dictionary<int, Design>();
        readonly Transform root;
        readonly Wakes wakes;
        float clock, nextWay;
        /// How many can be seen now (for the checks), and how many are under way.
        public int Showing => boats.Count;
        public int Count => all.Count;

        public static Travellers Make(ModernWarGame g) => new Travellers(g);

        Travellers(ModernWarGame g)
        {
            game = g;
            root = new GameObject("Boats of the others").transform;
            wakes = Wakes.Make(root);
        }

        public void Step(float dt)
        {
            clock += dt;
            foreach (var p in game.civs.minds.plans) if (!all.Exists(o => o.plan == p)) all.Add(new One { plan = p });
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var o = all[i];
                if (game.civs.minds.plans.Contains(o.plan)) { Sail(o, dt); continue; }
                Hide(o);
                all.RemoveAt(i);
            }
            wakes.Step(dt, boats);
        }

        void Sail(One o, float dt)
        {
            var p = o.plan;
            bool air = game.civs.Of(p.civ).character == Character.Flying;
            // (One way is looked for at a time, and not in every moment.)
            if (o.way == null)
            {
                if (clock < nextWay) return;
                nextWay = clock + 0.7f;
                var way = new List<Vector3>();
                Vector3 from = game.fleet.ways.Afloat(p.from.at), to = game.fleet.ways.Afloat(p.to.at);
                o.way = way;
                if (air) { (from, to) = (p.from.at, p.to.at); way.Add(to); }
                else if (!game.fleet.ways.Sea.Find(from, to, 0, way)) { way.Clear(); return; }
                way.Insert(0, from);
                o.along = new float[way.Count];
                for (int i = 1; i < way.Count; i++) o.along[i] = o.along[i - 1] + (way[i] - way[i - 1]).magnitude;
            }
            if (o.way.Count < 2) return;
            float k = p.stage == 1 ? 1f : Mathf.Clamp01(p.age / p.sail), whole = o.along[o.along.Length - 1], d = (p.stage == 2 ? 1f - k : k) * whole;
            int n = 1;
            while (n < o.along.Length - 1 && o.along[n] < d) n++;
            var at = Vector3.Lerp(o.way[n - 1], o.way[n], Mathf.InverseLerp(o.along[n - 1], o.along[n], d));
            at.y = air ? o.boat?.at.y ?? Mathf.Max(0f, game.world.Height(at.x, at.z)) + Vehicle.Cruise + 2f : 0f;
            // (Those who fly have landed when they are there.)
            bool seen = game.civs.Seen(at) && !(air && p.stage == 1);
            o.there = Mathf.MoveTowards(o.there, seen ? 1f : 0f, dt * 1.2f);
            if (o.there <= 0f) { Hide(o); return; }
            var v = o.boat;
            var ahead = (o.way[n] - o.way[n - 1]) * (p.stage == 2 ? -1f : 1f);
            float turn = ahead.sqrMagnitude > 0.01f ? Quaternion.LookRotation(new Vector3(ahead.x, 0f, ahead.z)).eulerAngles.y : 0f;
            if (v == null)
            {
                if (!designs.TryGetValue(p.civ, out var design)) designs[p.civ] = design = air ? Design.SurpriseAir(new System.Random(game.data.map * 3 + p.civ), x => x.start, game.civs.Of(p.civ).colour) : Design.SurpriseBoat(new System.Random(game.data.map * 3 + p.civ), x => x.start, game.civs.Of(p.civ).colour, false, true);
                v = o.boat = new Vehicle { design = design, n = design.Numbers(), side = p.civ, at = at, yaw = turn, calm = true, strength = 1f, most = 1f };
                v.body = new GameObject((air ? "Aircraft of the " : "Boat of the ") + game.civs.Of(p.civ).Name).AddComponent<VehicleBody>();
                v.body.transform.SetParent(root, false);
                v.body.Build(design);
                boats.Add(v);
            }
            v.at = at;
            v.yaw = Mathf.MoveTowardsAngle(v.yaw, turn, 50f * dt);
            v.pace = p.stage == 1 ? 0f : whole / p.sail;
            if (air) v.Pass(dt, game.world); else v.Float(clock);
            v.body.transform.localScale = Vector3.one * v.body.Scale * Mathf.SmoothStep(0.05f, 1f, o.there);
            v.body.Step(dt, 0f, clock, 1f);
        }

        void Hide(One o)
        {
            if (o.boat == null) return;
            boats.Remove(o.boat);
            CellAssets.Kill(o.boat.body.gameObject);
            o.boat = null;
        }

        public void Clear() { foreach (var o in all) Hide(o); all.Clear(); if (root != null) CellAssets.Kill(root.gameObject); }
    }

    /// A small white pennant on each place where a new city could be.
    public class Pennants
    {
        readonly ModernWarGame game;
        readonly Dictionary<PretendWorld.City, Transform> all = new Dictionary<PretendWorld.City, Transform>();
        readonly Transform root;
        Mesh mesh;
        float clock;

        public static Pennants Make(ModernWarGame g) { var p = new Pennants(g); p.Lay(); return p; }
        Pennants(ModernWarGame g) { game = g; root = new GameObject("Pennants").transform; }
        public int Count => all.Count;

        /// One where there is none yet, and none where there is a city.
        public void Lay()
        {
            foreach (var c in game.pretend.cities)
            {
                bool free = c.empty && !c.lookout;
                if (all.TryGetValue(c, out var t)) { if (!free) { CellAssets.Kill(t.gameObject); all.Remove(c); } continue; }
                if (!free) continue;
                if (mesh == null)
                {
                    var w = new Works();
                    w.Of(TribeStage.Craft.Kind.Wood, new Color(0.5f, 0.33f, 0.2f)).Round(Vector3.zero, 7, (0f, 0.09f), (4.6f, 0.06f));
                    w.Of(TribeStage.Craft.Kind.Cloth, new Color(1f, 0.97f, 0.9f)).Cloth(6, k => (new Vector3(k * 2.1f, 3.25f + 0.55f * k, 0f), new Vector3(k * 2.1f, 4.5f - 0.6f * k, 0f)), 0.12f);
                    w.Of(TribeStage.Craft.Kind.Stone, new Color(0.62f, 0.58f, 0.55f));
                    for (int i = 0; i < 7; i++) { float a = i * Mathf.PI * 2f / 7f; w.Ball(new Vector3(Mathf.Cos(a) * 0.5f, 0.12f, Mathf.Sin(a) * 0.5f), new Vector3(0.3f, 0.22f, 0.26f), 7, 5); }
                    mesh = w.Build("pennant");
                }
                var go = new GameObject("Pennant");
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(c.at.x, game.world.Height(c.at.x, c.at.z), c.at.z);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
                all[c] = go.transform;
            }
        }

        public void Step(float dt)
        {
            clock += dt;
            var cam = game.cam.transform;
            foreach (var t in all.Values)
            {
                float far = (cam.position - t.position).magnitude;
                t.localScale = Vector3.one * Mathf.Max(1f, far * 0.011f);
                t.rotation = Quaternion.Euler(0f, cam.eulerAngles.y + 14f * Mathf.Sin(clock * 0.8f + t.position.x), 0f);
            }
        }

        public void Clear() { if (mesh != null) CellAssets.Kill(mesh); if (root != null) CellAssets.Kill(root.gameObject); }
    }
}

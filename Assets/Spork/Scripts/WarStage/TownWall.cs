using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// The high log wall round the town on the second island. Its gate opens when you come without your gun in your hands; a
    /// shotgun breaks it.
    public class TownWall : IHittable
    {
        public const float Radius = 17.5f, High = 3.1f, Thick = 0.7f, GateHalf = 2.7f, Strong = 260f;
        /// What other guns than a shotgun can do to the gate.
        public const float SmallShots = 0.2f;

        readonly WarStageGame game;
        public readonly Vector3 at;
        /// The middle of the gate, and the way out through it.
        public Vector3 gate, outwards;
        /// Which way the gate is, seen from the middle (degrees).
        public float turn;
        public float health = Strong;
        public bool Broken => health <= 0f;
        /// Should it be open; and how far it is (0 to 1).
        public bool wantOpen;
        public float open;
        /// One can walk through.
        public bool Free => open > 0.55f;
        float broken, shake;
        Transform left, right;
        Vector3 along;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static Vector3 Dir(float turn) => Quaternion.Euler(0f, turn, 0f) * Vector3.forward;

        public TownWall(WarStageGame g, Vector3 middle, float home, Transform root, Color colour)
        {
            game = g;
            at = middle;
            // The gate looks towards the beach, as far as one can walk to it there.
            var way = new List<Vector3>();
            var strips = game.finder.walls;
            for (int i = 0; i < 24; i++)
            {
                turn = home + (i + 1) / 2 * (i % 2 == 0 ? 15f : -15f);
                Vector3 a = g.Ground(at + Dir(turn) * Radius), b = g.Ground(at + Dir(turn) * (Radius + 4f)), c = g.Ground(at + Dir(turn) * (Radius - 4f));
                if (i < 23 && (Mathf.Abs(a.y - b.y) > 1.6f || Mathf.Abs(a.y - c.y) > 1.6f || !g.Free(a, 2f) || !g.Free(b, 1f) || !g.Free(c, 1f))) continue;
                strips.Clear();
                strips.AddRange(Strips());
                g.finder.wallHigh = High;
                g.finder.Changed(at, Radius + 2f);
                if (g.finder.Find(g.startAt, c, way) && g.finder.Find(c, g.startAt, way)) break;
            }
            outwards = Dir(turn);
            along = Vector3.Cross(Vector3.up, outwards);
            gate = g.Ground(at + outwards * Radius);
            Model(root, colour);
            Step(0f);
        }

        /// How many degrees the gate takes up on each side of its middle.
        static float Half => Mathf.Asin(GateHalf / Radius) * Mathf.Rad2Deg;

        IEnumerable<WayFinder.Strip> Strips()
        {
            const int n = 28;
            float from = turn + Half, each = (360f - 2f * Half) / n;
            for (int i = 0; i < n; i++) yield return new WayFinder.Strip { a = at + Dir(from + i * each) * Radius, b = at + Dir(from + (i + 1) * each) * Radius, width = Thick };
        }

        /// Is this inside the wall?
        public bool Inside(Vector3 p) => Flat(p - at).magnitude < Radius;

        // ---------- The gate ----------

        (float x, float z) In(Vector3 p) => (Vector3.Dot(p - gate, along), Vector3.Dot(p - gate, outwards));

        /// The closed gate is in the way of somebody who takes this step.
        public bool Blocks(Vector3 from, Vector3 to)
        {
            if (Free) return false;
            var (x, z) = In(to);
            var (_, was) = In(from);
            return Mathf.Abs(x) < GateHalf + 0.4f && (Mathf.Abs(z) < 0.75f && Mathf.Abs(z) <= Mathf.Abs(was) || z * was < 0f && Mathf.Abs(z) < 3f);
        }

        /// A shot meets the closed gate here.
        public bool Solid(Vector3 p)
        {
            if (Free) return false;
            var (x, z) = In(p);
            return Mathf.Abs(x) < GateHalf && Mathf.Abs(z) < 0.22f && p.y < gate.y + High - 0.2f;
        }

        public bool Crossed(Vector3 a, Vector3 b, out Vector3 where)
        {
            where = b;
            if (Free) return false;
            for (int i = 1; i <= 3; i++) { where = Vector3.Lerp(a, b, i / 3f); if (Solid(where)) return true; }
            return false;
        }

        /// Your shot at it. (Nothing but a shotgun does much.)
        public bool Hit(float damage, Vector3 from, Vector3 hitAt)
        {
            if (Broken || Free) return false;
            bool big = game.data.war.Gun.type == GunType.Shotgun && !game.punch.Striking;
            health -= damage * (big ? 1f : SmallShots);
            shake = 1f;
            game.noises.Play(Noise.Hitwood, hitAt);
            game.look.puffs.Burst(hitAt, 0.12f, big ? 14 : 5, 2.6f, 0.7f, 0.2f, new Color(0.62f, 0.45f, 0.34f, 0.8f), 6f);
            game.sparks.Chips(hitAt, Vector3.ProjectOnPlane(from - hitAt, Vector3.up).normalized, big ? 22 : 8, new Color(0.5f, 0.34f, 0.22f), big ? 4.5f : 3f, true);
            game.camps.town?.GateHit(big);
            if (Broken) Break();
            return big;
        }

        void Break()
        {
            game.look.puffs.Burst(gate + Vector3.up * 1.2f, 1.6f, 40, 3.4f, 1.1f, 0.4f, new Color(0.7f, 0.55f, 0.42f, 0.7f), 4f);
            game.noises.Play(Noise.Gate, gate);
            game.camps.News("The gate is broken!");
        }

        /// Whole and closed again.
        public void Mend() { health = Strong; broken = open = 0f; wantOpen = false; Step(0f); }
        /// It stands open from the start.
        public void Stand() { wantOpen = true; open = 1f; Step(0f); }

        public void Step(float dt)
        {
            shake = Mathf.MoveTowards(shake, 0f, dt * 4f);
            if (Broken) { broken = Mathf.MoveTowards(broken, 1f, dt * 2.2f); open = Mathf.Max(open, broken); }
            else
            {
                // (Not while somebody stands in it.)
                bool free = wantOpen || Flat(game.player.transform.position - gate).magnitude > 3.2f;
                if (free) open = Mathf.MoveTowards(open, wantOpen ? 1f : 0f, dt / 1.1f);
            }
            float k = Mathf.SmoothStep(0f, 1f, open), jolt = 2.5f * shake * Mathf.Sin(shake * 30f);
            // Broken, the two halves fall inwards; else they swing.
            left.localRotation = Broken ? Quaternion.Euler(-86f * broken * broken, 0f, 0f) : Quaternion.Euler(0f, 104f * k + jolt, 0f);
            right.localRotation = Broken ? Quaternion.Euler(-84f * broken * broken, 0f, 0f) : Quaternion.Euler(0f, -104f * k - jolt, 0f);
        }

        // ---------- How it looks ----------

        void Model(Transform root, Color colour)
        {
            string key = $" {Island.Map} {turn:0}";
            Vector3 On(float a, float far) { var p = at + Dir(a) * far; return new Vector3(p.x - at.x, Island.Height(p.x, p.z) - at.y, p.z - at.z); }
            float from = turn + Half, round = 360f - 2f * Half;
            int n = Mathf.RoundToInt(round * Mathf.Deg2Rad * Radius / 0.43f);
            var holder = new GameObject("log wall").transform;
            holder.SetParent(root, false);
            float Tall(int i) => High - 0.25f + 0.16f * Mathf.Sin(i * 2.7f) + 0.1f * Mathf.Sin(i * 1.3f);
            // (Two browns, so that one sees the single logs.)
            for (int odd = 0; odd < 2; odd++)
            {
                int o = odd;
                Camps.Part(holder, $"logs town wall {o}" + key, o == 0 ? new Color(0.5f, 0.35f, 0.27f) : new Color(0.43f, 0.29f, 0.23f), b =>
                {
                    for (int i = o; i <= n; i += 2)
                    {
                        var p = On(from + round * i / n, Radius + 0.05f * Mathf.Sin(i * 3.1f));
                        StrangerHuts.Stick(b, p + Vector3.down * 0.9f, p + Vector3.up * Tall(i), 0.24f, 0.215f);
                    }
                });
            }
            Camps.Part(holder, "town wall cut ends" + key + " cut ends", new Color(0.86f, 0.7f, 0.5f), b => { for (int i = 0; i <= n; i++) MeshKit.Cone(b, Matrix4x4.TRS(On(from + round * i / n, Radius + 0.05f * Mathf.Sin(i * 3.1f)) + Vector3.up * Tall(i), Quaternion.Euler(-90f, 0f, 0f), Vector3.one), 6, 0.215f, 0.42f); });
            // Beams along it on both sides, tied with rope.
            Camps.Part(holder, "poles town wall" + key, StrangerHuts.Pole, b =>
            {
                for (int i = 0; i < n; i += 6)
                    foreach (float y in new[] { 0.75f, 2.15f })
                        foreach (float s in new[] { -0.3f, 0.3f })
                            StrangerHuts.Stick(b, On(from + round * i / n, Radius + s) + Vector3.up * y, On(from + round * Mathf.Min(n, i + 6.3f) / n, Radius + s) + Vector3.up * y, 0.095f, 0.085f);
            });
            Camps.Part(holder, "rope town wall" + key, StrangerHuts.Thatch, b =>
            {
                for (int i = 3; i < n; i += 6)
                    foreach (float y in new[] { 0.75f, 2.15f })
                    {
                        float a = from + round * i / n;
                        Vector3 p = On(a, Radius) + Vector3.up * y, d = Dir(a);
                        StrangerHuts.Bent(b, 14, 0.035f, t => p + d * (Mathf.Cos(t * StrangerHuts.Whole) * 0.42f) + Vector3.up * (Mathf.Sin(t * StrangerHuts.Whole) * 0.16f));
                    }
            });
            // Their round shields hang on the outside.
            void Shields(string name, Color c, float r, float off) => Camps.Part(holder, name + " town wall" + key + (name == "band" ? " painted band" : ""), c, b =>
            {
                for (int i = 9; i < n - 6; i += 18) MeshKit.Sphere(b, Matrix4x4.TRS(On(from + round * i / n, Radius + 0.36f + off) + Vector3.up * 1.5f, Quaternion.LookRotation(Dir(from + round * i / n)), new Vector3(r, r, 0.1f)), 20, 6);
            });
            Shields("cloth", new Color(0.95f, 0.88f, 0.74f), 0.62f, 0f);
            Shields("band", colour, 0.44f, 0.035f);
            Shields("stones", new Color(0.62f, 0.6f, 0.68f), 0.17f, 0.09f);

            // The gate: two thick posts with a beam over them, and two halves of planks.
            var g = new GameObject("gate").transform;
            g.SetParent(root, false);
            g.SetPositionAndRotation(gate, Quaternion.LookRotation(outwards));
            Camps.Part(g, "posts gate", StrangerHuts.Log, b =>
            {
                foreach (float s in new[] { -1f, 1f }) StrangerHuts.Tube(b, 8, 12, t => new Vector3(s * (GateHalf + 0.25f), -1f + 5.4f * t, 0f), t => Mathf.Lerp(0.34f, 0.26f, t));
                StrangerHuts.Tube(b, 10, 10, t => new Vector3((t - 0.5f) * 7.2f, 4f + 0.14f * Mathf.Sin(t * Mathf.PI), 0f), t => 0.2f);
            });
            Camps.Part(g, "gate painted band", colour, b => { foreach (float s in new[] { -1f, 1f }) foreach (float y in new[] { 1.7f, 3.2f }) StrangerHuts.Stick(b, new Vector3(s * (GateHalf + 0.25f), y, 0f), new Vector3(s * (GateHalf + 0.25f), y + 0.28f, 0f), 0.345f, 0.335f); });
            Camps.Part(g, "horns gate", new Color(0.93f, 0.88f, 0.78f), b => { foreach (float s in new[] { -1f, 1f }) StrangerHuts.Tube(b, 12, 9, t => new Vector3(s * (0.3f + 1.1f * Mathf.Sin(t * 1.9f)), 4.15f + 1.25f * t, 0f), t => Mathf.Lerp(0.15f, 0.02f, t)); });
            Transform Leaf(float s)
            {
                var leaf = new GameObject("leaf").transform;
                leaf.SetParent(g, false);
                leaf.localPosition = new Vector3(s * GateHalf, 0f, 0f);
                string side = s < 0f ? "l" : "r";
                Camps.Part(leaf, "planks gate " + side, new Color(0.6f, 0.42f, 0.3f), b => { for (int i = 0; i < 6; i++) StrangerHuts.Stick(b, new Vector3(-s * (0.24f + i * 0.44f), 0.05f, 0f), new Vector3(-s * (0.24f + i * 0.44f), High - 0.25f + 0.09f * Mathf.Sin(i * 2f + s), 0f), 0.225f, 0.215f); });
                Camps.Part(leaf, "frame gate " + side, StrangerHuts.Log, b =>
                {
                    foreach (float y in new[] { 0.55f, 2.25f }) StrangerHuts.Stick(b, new Vector3(-s * 0.05f, y, 0.2f), new Vector3(-s * 2.62f, y, 0.2f), 0.11f, 0.11f);
                    StrangerHuts.Stick(b, new Vector3(-s * 0.15f, 0.6f, 0.22f), new Vector3(-s * 2.5f, 2.2f, 0.22f), 0.09f, 0.09f);
                });
                Camps.Part(leaf, "studs gate " + side, new Color(0.42f, 0.42f, 0.5f), b => { foreach (float y in new[] { 0.55f, 2.25f }) for (int i = 0; i < 6; i++) MeshKit.Sphere(b, MeshKit.TRS(new Vector3(-s * (0.24f + i * 0.44f), y, 0.31f), Vector3.zero, Vector3.one * 0.075f), 10, 6); });
                return leaf;
            }
            left = Leaf(-1f);
            right = Leaf(1f);
        }

        // ---------- Towers ----------

        public const float TowerHigh = 3.7f;

        /// A place to look out from: a floor on four legs with a rail and a roof of reeds. Gives where one stands on it.
        public static Vector3 Tower(Camps camps, Transform root, Vector3 p, float turn, Color colour)
        {
            var t = new GameObject("tower").transform;
            t.SetParent(root, false);
            t.SetPositionAndRotation(p, Quaternion.Euler(0f, turn, 0f));
            Vector3 C(int i, float r, float y) { float a = (i + 0.5f) * Mathf.PI * 0.5f; return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
            Camps.Part(t, "legs tower", StrangerHuts.Log, b =>
            {
                for (int i = 0; i < 4; i++)
                {
                    StrangerHuts.Stick(b, C(i, 1.75f, -0.9f), C(i, 1.5f, TowerHigh + 2.5f), 0.15f, 0.11f);
                    StrangerHuts.Stick(b, C(i, 1.68f, 0.5f), C(i + 1, 1.55f, TowerHigh - 0.4f), 0.075f, 0.07f);
                    StrangerHuts.Stick(b, C(i, 1.6f, TowerHigh + 0.62f), C(i + 1, 1.6f, TowerHigh + 0.62f), 0.075f, 0.075f);
                }
                foreach (float s in new[] { -0.32f, 0.32f }) StrangerHuts.Stick(b, new Vector3(s, -0.3f, -2.1f), new Vector3(s, TowerHigh + 0.5f, -1.2f), 0.06f, 0.05f);
                for (int i = 0; i < 8; i++) { float k = (i + 0.7f) / 9f; StrangerHuts.Stick(b, new Vector3(-0.36f, k * TowerHigh, -2.05f + 0.85f * k), new Vector3(0.36f, k * TowerHigh, -2.05f + 0.85f * k), 0.04f, 0.04f); }
            });
            Camps.Part(t, "planks tower", new Color(0.62f, 0.44f, 0.31f), b => { for (int i = 0; i < 8; i++) StrangerHuts.Stick(b, new Vector3(-1.32f + i * 0.377f, TowerHigh - 0.13f, -1.32f), new Vector3(-1.32f + i * 0.377f, TowerHigh - 0.13f, 1.32f), 0.19f, 0.19f); });
            Camps.Part(t, "roof tower", StrangerHuts.Thatch, b => { MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, TowerHigh + 2.3f, 0f), new Vector3(-90f, 0f, 0f), Vector3.one), 20, 2.15f, 1.5f, 0.1f); });
            Camps.Part(t, "tower painted band", colour, b => MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, TowerHigh + 2.2f, 0f), new Vector3(-90f, 0f, 0f), Vector3.one), 20, 2.2f, 0.16f, 2.1f));
            Camps.Part(t, "cloth tower", colour, b => StrangerHuts.Sheet(b, 10, 5, (u, v) => new Vector3((u - 0.5f) * 1.7f, TowerHigh + 0.6f - v * 0.75f, 1.2f + 0.05f * Mathf.Sin(u * 9f) * v)));
            camps.Block(p, 1.35f, TowerHigh - 0.35f);
            return p + Vector3.up * TowerHigh;
        }

        /// A cannon far too big for anybody, on a frame of logs: the pride of the tribe with the big guns.
        public static void BigGun(Camps camps, Transform root, Vector3 p, float turn, Color colour)
        {
            var t = new GameObject("huge gun").transform;
            t.SetParent(root, false);
            t.SetPositionAndRotation(p, Quaternion.Euler(0f, turn, 0f));
            Camps.Part(t, "logs huge gun", StrangerHuts.Log, b =>
            {
                foreach (float z in new[] { -1.1f, 1.3f }) foreach (float s in new[] { -1f, 1f }) StrangerHuts.Stick(b, new Vector3(s * 1.1f, -0.6f, z), new Vector3(-s * 0.35f, z < 0f ? 1.9f : 2.75f, z), 0.17f, 0.14f);
                foreach (float s in new[] { -1f, 1f }) StrangerHuts.Stick(b, new Vector3(s * 0.85f, 0.25f, -1.7f), new Vector3(s * 0.85f, 0.25f, 1.9f), 0.16f, 0.16f);
            });
            Camps.Part(t, "rope huge gun", StrangerHuts.Thatch, b => { foreach (float z in new[] { -1.1f, 1.3f }) StrangerHuts.Bent(b, 20, 0.05f, k => new Vector3(Mathf.Cos(k * StrangerHuts.Whole) * 0.4f, (z < 0f ? 1.6f : 2.3f) + Mathf.Sin(k * StrangerHuts.Whole) * 0.5f, z)); });
            var gun = new GameObject("gun").AddComponent<GunBody>();
            gun.transform.SetParent(t, false);
            gun.Build(GunDesign.Ready(GunType.Shotgun, colour));
            gun.transform.localPosition = new Vector3(0f, 1.75f, -0.9f);
            gun.transform.localRotation = Quaternion.Euler(-19f, 0f, 0f);
            gun.transform.localScale = Vector3.one * 8.5f;
            camps.Block(p, 1.5f, 3f);
        }
    }
}

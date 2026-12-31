using System.Collections.Generic;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Who shoots at whom, and what a hit does.
    public partial class Fleet
    {
        /// From how far off somebody who has nothing to do goes for an enemy, and how far from its post.
        const float Sees = 19f, Leash = 17f;
        /// For how long a net holds, and how much of all one can take has to be moved until somebody goes home in peace.
        public const float NetTime = 4.5f, HeartShare = 0.6f;

        static bool Against(Target a, Target b) => a.Team != b.Team && (a.Team == 0 || b.Team == 0) && !a.calm && !b.calm;
        public IEnumerable<Target> Targets() { foreach (var v in yours) yield return v; foreach (var v in others) yield return v; foreach (var f in forts) yield return f; }

        /// Can it do anything to that at all? (A ram has to get there: boats to boats, vehicles to what is on land.)
        static bool Reaches(Target of, Target t) => !(of is Vehicle v) || v.n.arm != Arm.Ram || (t is Vehicle u ? v.design.kind == u.design.kind : v.Land);

        /// The nearest enemy within this far; vehicles before buildings.
        Target Nearest(Target of, Vector3 from, float within, bool onlyVehicles)
        {
            Target best = null;
            float least = within;
            foreach (var t in Targets())
            {
                if (!t.Stands || !Against(of, t) || !Reaches(of, t) || onlyVehicles && !(t is Vehicle)) continue;
                float far = t.Far(from) + (t is Vehicle ? 0f : 5f);
                if (t.Far(from) <= within && far < least + (t is Vehicle ? 0f : 5f)) (least, best) = (far, t);
            }
            return best;
        }

        void Think(float dt)
        {
            foreach (var v in All)
            {
                if (v.order == Vehicle.Order.Leave || v.aboard != null) { v.foe = null; continue; }
                if ((v.think -= dt) <= 0f) { v.think = 0.4f; Decide(v); }
                if (v.foe != null && v.cool <= 0f) Shoot(v, v.foe);
            }
            foreach (var f in forts)
            {
                if (!f.tower || !f.Stands || (f.cool -= dt) > 0f) continue;
                var t = Nearest(f, f.at, Fort.Reach, true);
                if (t == null) { f.cool = 0.4f; continue; }
                f.cool = Fort.Every / f.quick * R(0.9f, 1.1f);
                shots.Fire(Arm.Thrower, f.at + Vector3.up * 8.6f, t, Fort.Hit, f, Hidden(t), 26f);
                game.sounds.War("Throw", f.at, 0.5f, 0.12f);
            }
        }

        void Decide(Vehicle v)
        {
            bool kind = v.n.Kind || v.n.arm == Arm.Smoke;
            float reach = Mathf.Max(1.6f, v.n.reach);
            if (v.target != null && !v.target.Stands) { v.target = null; if (v.order == Vehicle.Order.Attack) v.Stop(); }
            if (v.order == Vehicle.Order.Attack && v.target != null)
            {
                bool there = v.target.Far(v.at) < reach * 0.92f;
                // (Presents are for people, not for walls.)
                v.foe = there && !(kind && v.n.arm != Arm.Smoke && v.target is Fort) ? v.target : Nearest(v, v.at, reach, kind);
                if (there) { v.way = null; v.wants = false; }
                else if (!v.Moving || (v.target.At - v.goal).magnitude > 4f) { v.goal = v.target.At; v.wants = true; }
                return;
            }
            v.foe = Nearest(v, v.at, reach, kind);
            if (v.Moving && v.order != Vehicle.Order.None || v.n.arm == Arm.None) return;
            // (A ferry with somebody on board looks for no quarrel, and neither does one that is fetching somebody.)
            if (v.cargo.Count > 0 || v.Boat && (trips.Exists(t => t.boat == v) || game.civs.Busy(v))) return;
            // Nothing to do: it goes for whoever comes near, but not far from where it was left.
            float further = v.Air ? 10f : v.Boat ? 14f : 0f;
            // (One that is badly hurt stays on the airfield and is mended.)
            if (v.down && v.strength < v.most * 0.6f) return;
            var near = v.foe == null ? Nearest(v, v.at, (v.guard ? Sees + 7f : Sees) + further, kind) : null;
            float astray = Vector3.ProjectOnPlane(v.at - v.post, Vector3.up).magnitude;
            if (near != null && near.Far(v.post) < Leash + further + reach && astray < Leash + further) { v.goal = near.At; v.wants = !v.Moving || (v.way != null && (v.way[v.way.Count - 1] - near.At).magnitude > 4f); }
            else if (v.foe != null) { v.way = null; v.wants = false; }
            else if (v.Air && v.berth.HasValue) { if (!v.down && !v.Moving) v.Send(Vehicle.Order.Home, v.berth.Value); }
            else if (astray > (v.Air ? 2f * v.Wide + 6f : v.Boat ? 9f : 2.5f) && !v.Moving) { v.goal = v.post; v.wants = true; }
        }

        /// Is it in the smoke?
        bool Hidden(Target t)
        {
            foreach (var c in clouds) if ((c.at - t.At).magnitude < c.wide) return R(0f, 1f) < 0.65f;
            return false;
        }

        void Shoot(Vehicle v, Target t)
        {
            var from = v.body.MuzzleAt;
            // The weapon has to look there first.
            if (v.n.arm != Arm.Smoke && v.n.arm != Arm.Ram && v.n.arm != Arm.Gifts)
            {
                float want = Mathf.DeltaAngle(v.yaw, Quaternion.LookRotation(Vector3.ProjectOnPlane(t.At - v.at, Vector3.up) + Vector3.forward * 1e-4f).eulerAngles.y);
                if (Mathf.Abs(Mathf.DeltaAngle(v.body.Aim, want)) > 9f) return;
            }
            v.cool = v.n.every * R(0.92f, 1.08f);
            var way = (t.Middle - from).normalized;
            bool wide = v.n.arm != Arm.Ram && Hidden(t);
            var puffs = game.look.puffs;
            switch (v.n.arm)
            {
                case Arm.Thrower:
                    shots.Fire(Arm.Thrower, from, t, v.n.hit, v, wide, 23f);
                    v.body.Kick(0.32f);
                    sparks.Flash(from, way, 4f);
                    for (int i = 0; i < 4; i++) puffs.Add(from + way * 0.3f * i, way * R(0.8f, 2.4f) + Vector3.up * 0.5f, R(0.6f, 1.1f), 0.18f, R(0.45f, 0.8f), new Color(0.93f, 0.89f, 0.88f, 0.5f));
                    game.sounds.War("Biggun", v.at, 0.5f, 0.15f, "Thrower");
                    break;
                case Arm.Rattler:
                    shots.Fire(Arm.Rattler, from, t, v.n.hit, v, wide || R(0f, 1f) < 0.12f, 44f);
                    v.body.Kick(0.05f);
                    sparks.Flash(from, way, 1.7f);
                    game.sounds.War("Fast", v.at, 0.28f, 0.16f, "Rattler");
                    break;
                case Arm.Net:
                    shots.Fire(Arm.Net, from, t, v.n.hit, v, wide, 19f);
                    v.body.Kick(0.2f);
                    puffs.Add(from, way * 1.5f, 0.6f, 0.2f, 0.6f, new Color(0.93f, 0.89f, 0.88f, 0.4f));
                    game.sounds.War("Throw", v.at, 0.6f, 0.15f);
                    break;
                case Arm.Gifts:
                    shots.Fire(Arm.Gifts, from, t, v.n.hit, v, false, 12f);
                    game.sounds.War("Throw", v.at, 0.3f, 0.2f);
                    break;
                case Arm.Horn:
                    Rings(from, way);
                    v.body.Kick(0.12f);
                    game.sounds.War("Horn", v.at, 0.22f, 2.4f, "Toot");
                    foreach (var o in Targets()) if (o is Vehicle u && u.Stands && Against(v, u) && u.Far(v.at) <= v.n.reach && Vector3.Angle(way, u.Middle - from) < 40f) Move(u, v.n.hit);
                    break;
                case Arm.Smoke:
                    clouds.Add(new Cloud { at = v.at, wide = 7.5f * v.design.In(PartSlot.Weapon).size, left = 6.5f });
                    game.sounds.War("Fizz", v.at, 0.3f, 1f);
                    break;
                case Arm.Ram:
                    v.body.Kick(-0.55f);
                    Land(Arm.Ram, from, v.Ahead, t, v.n.hit, v);
                    break;
            }
        }

        /// Music or a basket for the people of a city: nobody is hit.
        public void Please(Vehicle v, Fort hall)
        {
            var from = v.body.MuzzleAt;
            var way = (hall.Middle - from).normalized;
            if (v.n.arm == Arm.Gifts) { shots.Fire(Arm.Gifts, from, hall, 0f, v, false, 17f); game.sounds.War("Throw", v.at, 0.3f, 0.2f); return; }
            Rings(from, way);
            v.body.Kick(0.12f);
            game.sounds.War("Horn", v.at, 0.2f, 6f, "Toot");
            sparks.Glint(hall.At + Turn() * Vector3.forward * R(5f, 9f) + Vector3.up * 2.5f, 0.9f, new Color(1f, 0.8f, 0.5f));
        }

        /// Rings of sound go out.
        void Rings(Vector3 from, Vector3 way)
        {
            for (int i = 0; i < 9; i++) { float a = i * Mathf.PI * 2f / 9f; var side = Vector3.Cross(Vector3.up, way) * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a); game.look.puffs.Add(from + side * 0.35f, way * 7f + side * 1.6f, 0.8f, 0.09f, 0.26f, new Color(1f, 0.86f, 0.5f, 0.6f), 0f, 0.35f); }
        }

        /// Somebody is happy.
        public void Glad(Vehicle v) { for (int i = 0; i < 5; i++) sparks.Glint(v.Middle + Vector3.up * R(1f, 2.4f) + Turn() * Vector3.forward * R(0.5f, 2.5f), 1f, new Color(1f, 0.75f, 0.6f)); }

        // ---------- Hits ----------

        /// How much a weapon does to a building, for each it does to a vehicle.
        public static float OnBuildings(Arm a) => a == Arm.Thrower ? 1.6f : a == Arm.Ram ? 1.25f : a == Arm.Rattler ? 0.3f : 0.4f;

        /// Something landed there. hit: whom it met (null: only the ground).
        public void Land(Arm arm, Vector3 at, Vector3 way, Target hit, float much, Target by)
        {
            var puffs = game.look.puffs;
            if (hit == null)
            {
                var ground = game.world.On(at);
                if (game.world.Depth(at.x, at.z) > 0.2f) { if (arm == Arm.Rattler) puffs.Add(ground, Vector3.up * 1.2f, 0.4f, 0.08f, 0.22f, White); else Splash(ground, 1.3f); return; }
                if (arm == Arm.Rattler) { puffs.Add(ground, Vector3.up * 0.8f, 0.45f, 0.08f, 0.24f, LandLook.Dust(ground, 0.4f)); return; }
                puffs.Burst(ground, 0.3f, 7, 1.6f, 0.8f, 0.42f, LandLook.Dust(ground, 0.5f));
                game.sounds.War("Hitdirt", at, 0.4f, 0.1f);
                return;
            }
            if (arm == Arm.Gifts) { sparks.Glint(at + Vector3.up * 0.8f, 0.8f, new Color(1f, 0.86f, 0.5f)); if (hit is Vehicle g) Move(g, much); return; }
            bool building = hit is Fort;
            var c = building ? new Color(0.8f, 0.74f, 0.64f) : ((Vehicle)hit).design.second;
            sparks.Chips(at, -way, arm == Arm.Rattler ? 3 : 14, c, arm == Arm.Rattler ? 2.4f : 4f, arm != Arm.Net);
            if (arm != Arm.Rattler) puffs.Burst(at, 0.2f, 5, 1.3f, 0.7f, 0.45f, new Color(0.9f, 0.85f, 0.82f, 0.45f));
            game.sounds.War(building ? "Rocks" : "Hitwood", at, arm == Arm.Rattler ? 0.22f : 0.55f, arm == Arm.Rattler ? 0.2f : 0.08f);
            if (hit is Vehicle v)
            {
                if (arm == Arm.Net) v.caught = NetTime;
                // (Whoever runs into quills hurts itself.)
                if (arm == Arm.Ram && v.n.quills && by is Vehicle r) Hurt(r, much * 0.4f, v);
            }
            Hurt(hit, building ? much * OnBuildings(arm) : much * Strong(arm, by, hit), by);
        }

        public void Hurt(Target t, float much, Target by)
        {
            if (!t.Stands) return;
            if (t.Team == 0 && by != null && by.Team != 0) much *= Spork.Menu.GameSettings.Hurts;
            t.strength -= much;
            t.sinceHit = 0f;
            if (t is Vehicle v)
            {
                // Who is shot at from further off than it can see goes for whoever did it.
                if (by is Vehicle b && v.order == Vehicle.Order.None && v.foe == null && !v.Moving && b.Stands) { v.goal = b.at; if (Vector3.ProjectOnPlane(v.at - v.post, Vector3.up).magnitude < Leash) v.wants = true; }
                if (v.strength > 0f) return;
                Break(v);
                if (v.Team != 0) beaten++;
                game.Fell(v);
                return;
            }
            var f = (Fort)t;
            if (f.strength <= 0f) game.raids.Fallen(f);
        }

        /// Horns and presents: enough of them, and it goes home.
        void Move(Vehicle v, float much)
        {
            v.heart += much;
            if (v.heart < v.most * HeartShare || v.order == Vehicle.Order.Leave) return;
            for (int i = 0; i < 3; i++) sparks.Glint(v.Middle + Vector3.up * 1.2f + Turn() * Vector3.forward * 0.8f, 0.9f, new Color(1f, 0.7f, 0.75f));
            if (v.side != 0) swayed++;
            game.raids.SendHome(v);
            game.Swayed(v);
        }

        // ---------- Smoke and nets ----------

        class Cloud { public Vector3 at; public float wide, left; }
        readonly List<Cloud> clouds = new List<Cloud>();

        void Clouds(float dt)
        {
            for (int i = clouds.Count - 1; i >= 0; i--)
            {
                var c = clouds[i];
                if ((c.left -= dt) <= 0f) { clouds.RemoveAt(i); continue; }
                if (R(0f, 1f) < dt * 9f) game.look.puffs.Add(c.at + Turn() * Vector3.forward * R(0f, c.wide * 0.8f) + Vector3.up * R(0.3f, 1.4f), Vector3.up * 0.35f + LandLook.Wind * 0.3f, R(2f, 3f), 0.8f, R(1.8f, 2.6f), new Color(0.72f, 0.67f, 0.78f, 0.5f));
            }
        }

        Mesh netMesh;
        readonly List<Transform> nets = new List<Transform>();

        /// The nets lie over whoever is caught.
        void Nets()
        {
            int k = 0;
            foreach (var v in All)
            {
                if (v.caught <= 0f) continue;
                if (netMesh == null)
                {
                    var w = new Works();
                    w.Of(Craft.Kind.Reeds, new Color(0.95f, 0.88f, 0.72f));
                    Vector3 P(int i, int j) { float x = (i - 4) / 4f, z = (j - 4) / 4f; return new Vector3(x * 1.35f, 0.25f + 1.55f * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)), 4f)), 0.6f), z * 2.1f); }
                    for (int i = 0; i <= 8; i++) for (int j = 0; j < 8; j++) { w.Rod(P(i, j), P(i, j + 1), 0.03f, -1f, 4); w.Rod(P(j, i), P(j + 1, i), 0.03f, -1f, 4); }
                    w.Of(Craft.Kind.Stone, new Color(0.5f, 0.46f, 0.44f));
                    for (int i = 0; i <= 8; i += 2) foreach (int j in new[] { 0, 8 }) { w.Ball(P(i, j), Vector3.one * 0.11f, 6, 4); w.Ball(P(j, i), Vector3.one * 0.11f, 6, 4); }
                    netMesh = w.Build("net");
                }
                if (k == nets.Count)
                {
                    var t = new GameObject("net").transform;
                    t.SetParent(transform, false);
                    t.gameObject.AddComponent<MeshFilter>().sharedMesh = netMesh;
                    t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Sea.Look("Works");
                    nets.Add(t);
                }
                nets[k].gameObject.SetActive(true);
                nets[k].SetPositionAndRotation(v.at, v.body.transform.rotation);
                nets[k].localScale = Vector3.one * v.body.Scale;
                k++;
            }
            for (; k < nets.Count; k++) if (nets[k].gameObject.activeSelf) nets[k].gameObject.SetActive(false);
        }
    }
}

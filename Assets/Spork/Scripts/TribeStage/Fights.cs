using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// What a group you picked can do in a fight.
    public enum Trick { WarCry, ShieldsUp, Charge }

    /// The fights between the tribes: who goes for whom, the tricks, and what is left behind (a little stone with a flower, and
    /// whatever was being carried).
    public class Fights : MonoBehaviour
    {
        public const float CryTime = 8f, ShieldTime = 8f, ChargeTime = 6f;
        /// How long each trick takes to be ready again.
        public static readonly float[] Again = { 40f, 30f, 30f };
        /// How far off guards see raiders, others see an angry stranger, and strangers see you near their fire.
        public const float RaidSight = 45f, Sight = 16f, NearVillage = 24f, VillageSight = 80f, ChargeSight = 40f;
        public const float FallTime = 2.4f;
        public const int MostGraves = 40;

        /// Seconds until each trick can be used again.
        public readonly float[] wait = new float[3];

        [System.Serializable]
        public class Grave
        {
            public Vector3 at;
            public float left, turn;
            [System.NonSerialized] public Transform model;
        }
        public readonly List<Grave> graves = new List<Grave>();
        class Falling { public Transform t; public float age, height; public Quaternion turn; public Vector3 at, scale; }
        readonly List<Falling> falling = new List<Falling>();
        readonly List<Member> dead = new List<Member>();
        /// How many of yours have fallen in this game (for the words on the screen).
        TribeStageGame game;
        float clock, nextLook;

        public void Init(TribeStageGame g) => game = g;

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // ---------- Who fights whom ----------

        static Member Nearest(IEnumerable<Member> of, Vector3 to, float within)
        {
            Member best = null;
            foreach (var o in of)
            {
                if (!o.CanFight) continue;
                float d = Flat(o.Position, to);
                if (d >= within) continue;
                within = d;
                best = o;
            }
            return best;
        }

        /// The next one to go for, or null if there is nobody near.
        public Member NextFoe(Member m)
        {
            // A giant only minds those who hit it; the fierce ones whoever is near their nest.
            if (m.Giant) return Nearest(game.wild.Yours.Where(o => o.foe == m), m.Position, TribeWild.GiantSight);
            if (m.Wild) return Nearest(game.wild.Yours.Where(o => Flat(o.Position, m.village.at) < TribeWild.NestLeash), m.Position, Sight);
            if (!m.Mine && !m.Ally)
            {
                // Raiders only hit back. The others keep you away from their village.
                if (m.Guest && game.strangers.Trap) return Nearest(game.home.members, m.Position, VillageSight);
                if (m.trip != Member.Trip.None) return null;
                return Nearest(game.home.members, m.Position, Flat(m.Position, m.village.at) < NearVillage ? Sight * 1.5f : Sight);
            }
            Member best = null;
            float bestD = float.MaxValue;
            foreach (var t in game.strangers.tribes)
            {
                if (t.village == null || t.begging) continue;
                foreach (var o in t.village.members)
                {
                    if (!o.CanFight || !o.Raiding && !t.Angry) continue;
                    float d = Flat(o.Position, m.Position);
                    if (d < bestD && d < (t == m.assault ? VillageSight : o.Raiding ? RaidSight : Sight)) { bestD = d; best = o; }
                }
            }
            foreach (var o in game.wild.Threats)
            {
                float d = Flat(o.Position, m.Position);
                if (o.Giant && !m.told && m.health < Member.Brave && m.foe != o) continue;
                if (d < bestD && d < (o.Giant && (m.job == Job.Guard || m.Ally) ? RaidSight : Sight)) { bestD = d; best = o; }
            }
            return best;
        }

        /// Everyone picked goes for this wild one: a fierce creature, or a giant. How many went.
        public int Attack(Member wild)
        {
            int sent = 0;
            foreach (var m in game.orders.picked)
            {
                if (!m.CanFight) continue;
                m.EndFight();
                m.Fight(wild);
                m.told = true;
                sent++;
            }
            return sent;
        }

        /// Everyone picked goes for this tribe (with nobody picked: your guards and hunters), this one of them first. How many went.
        public int Attack(StrangerTribe t, Member first = null)
        {
            if (!t.CanBeAttacked) return 0;
            var who = game.orders.picked.FindAll(m => m.CanFight);
            if (who.Count == 0) who = game.home.members.FindAll(m => m.CanFight && (m.job == Job.Guard || m.job == Job.Hunter));
            if (who.Count == 0) return 0;
            // (Fighting off a raider doesn't start a war with the whole tribe.)
            if (first == null || !first.Raiding) game.strangers.War(t);
            int sent = 0;
            foreach (var m in who)
            {
                var foe = first != null && first.CanFight ? first : Nearest(t.village.members, m.Position, float.MaxValue);
                if (foe == null) continue;
                m.EndFight();
                m.Fight(foe, first != null && first.Raiding ? null : t);
                sent++;
            }
            return sent;
        }

        /// The enemy under the pointer: one of an angry tribe, a raider, or a fierce creature. Null if there is none.
        public Member Under(Ray ray)
        {
            float ground = LandCamera.GroundUnder(ray, out var hit) ? (hit - ray.origin).magnitude + 2f : 600f, best = float.MaxValue;
            Member found = null;
            void Try(Member m)
            {
                float along = Vector3.Dot(m.Middle - ray.origin, ray.direction), r = Mathf.Max(m.Radius, m.Height * 0.5f) * 1.2f;
                if (along <= 0f || along > ground + r || along - r >= best || (ray.GetPoint(along) - m.Middle).magnitude > Mathf.Max(r, along * 0.016f)) return;
                best = along - r;
                found = m;
            }
            foreach (var t in game.strangers.tribes)
            {
                if (t.village == null || t.begging) continue;
                foreach (var m in t.village.members) if (m.CanFight && (m.Raiding || t.Angry)) Try(m);
            }
            foreach (var n in game.wild.nests) if (n.entry.kind == CreatureKind.Fierce) foreach (var m in n.village.members) if (m.CanFight) Try(m);
            if (game.wild.GiantHere && game.wild.giant.CanFight) Try(game.wild.giant);
            return found;
        }

        /// Somebody was hit.
        public void Hurt(Member m, Member by)
        {
            var puffs = game.look.puffs;
            var at = by != null ? Vector3.Lerp(m.Middle, by.Middle, 0.3f) : m.Middle;
            puffs.Burst(at, 0.15f, 5, 2.4f, 0.35f, 0.16f, new Color(1f, 0.86f, 0.5f, 0.9f));
            var t = m.village.tribe ?? by?.village.tribe;
            // While they are angry every blow keeps them so.
            if (t != null && t.Angry) t.angry = Strangers.AngryTime;
            else if (m.village.tribe != null && by != null && by.Mine && !m.Raiding) game.strangers.War(m.village.tribe);
        }

        /// Somebody died (it is taken out of its tribe at the end of this moment).
        public void Died(Member m)
        {
            dead.Add(m);
            if (m.load > 0) Drop(m.carrying, m.load, m.Position);
            if (m.hides > 0) Drop(Good.Hide, m.hides, m.Position + Vector3.right * 0.8f);
            m.load = m.hides = 0;
        }

        /// A chief was beaten.
        public void Beat(Member chief)
        {
            game.look.puffs.Burst(chief.Middle, 0.5f, 16, 2.6f, 0.8f, 0.4f, new Color(1f, 0.95f, 0.8f, 0.8f));
            if (chief.Ally) game.hud.Event("Your friend the " + chief.body.design.name + " is hurt. It rests by the fire until it is well.", 6f, true);
            else if (chief.Mine) game.hud.Event("Your chief is beaten! It limps to the fire and needs a minute and a half to get well.", 7f, true);
            else game.hud.Event("The chief of the " + chief.village.title + " is beaten and limps home.", 5f);
        }

        // ---------- The tricks ----------

        public static string Name(Trick t) => t switch { Trick.WarCry => "War cry", Trick.ShieldsUp => "Shields up", _ => "Charge!" };
        public static string Does(Trick t) => t switch { Trick.WarCry => "they hit harder", Trick.ShieldsUp => "half as hurt, but slow", _ => "run, and hit 3 times as hard" };
        public bool Known(Trick t) => t != Trick.ShieldsUp || game.home.Knows(Idea.Shields);

        /// Is there anybody to fight at all? (Then the tricks show when somebody is picked.)
        public bool Danger => game.strangers.tribes.Exists(t => t.village != null && (t.Angry || t.Raiding)) || game.wild.Threats.Any();

        /// Everyone picked does this now. False if they can't.
        public bool Use(Trick t)
        {
            var who = game.orders.picked.FindAll(m => m.CanFight);
            if (who.Count == 0 || !Known(t) || wait[(int)t] > 0f) return false;
            var puffs = game.look.puffs;
            if (t == Trick.Charge)
            {
                int went = 0;
                foreach (var m in who)
                {
                    var foe = m.foe != null && m.foe.CanFight ? m.foe : null;
                    if (foe == null)
                    {
                        float near = ChargeSight;
                        foreach (var s in game.strangers.tribes)
                        {
                            if (s.village == null || s.begging) continue;
                            var o = Nearest(s.Angry ? s.village.members : s.village.members.FindAll(x => x.Raiding), m.Position, near);
                            if (o != null) { foe = o; near = Flat(o.Position, m.Position); }
                        }
                        foe = Nearest(game.wild.Threats, m.Position, near) ?? foe;
                    }
                    if (foe == null) continue;
                    m.Fight(foe);
                    m.charge = ChargeTime;
                    puffs.Burst(m.Position, m.Radius, 9, 2.2f, 0.7f, 0.4f, LandLook.Dust(m.Position, 0.6f));
                    went++;
                }
                if (went == 0) { game.hud.Toast("There is nobody near to charge at.", 3f); return false; }
            }
            else
                foreach (var m in who)
                {
                    if (t == Trick.WarCry)
                    {
                        m.cry = CryTime * (game.home.Knows(Idea.Drums) ? 2f : 1f);
                        m.body.MouthVisual?.Act(clock);
                        puffs.Burst(m.Position + Vector3.up * m.Height, 0.3f, 10, 3f, 0.7f, 0.25f, new Color(1f, 0.55f, 0.2f, 0.9f));
                    }
                    else
                    {
                        m.shield = ShieldTime;
                        m.wear.Show(Job.Guard);
                        puffs.Burst(m.Middle, 0.4f, 8, 1.6f, 0.5f, 0.2f, new Color(0.6f, 0.9f, 1f, 0.8f));
                    }
                }
            wait[(int)t] = Again[(int)t];
            return true;
        }

        // ---------- What is left behind ----------

        /// Goods fall on the ground; whoever has nothing better to do brings them home.
        public void Drop(Good good, int much, Vector3 at)
        {
            var bundle = new GameObject("dropped " + good).transform;
            bundle.SetParent(transform, false);
            at.y = game.finder.GroundY(at.x, at.z);
            bundle.position = at;
            Village.Piece(bundle, "heap", JobWear.GoodMesh(good, 1), CellAssets.part, JobWear.GoodColor(good));
            game.sites.all.Insert(0, new Worksite { work = Work.Dropped, shell = bundle, good = good, much = much, at = at, radius = 0.1f, middle = at + Vector3.up * 0.3f, size = 0.8f });
        }

        void Bury(Vector3 at)
        {
            if (graves.Count >= MostGraves) { CellAssets.Kill(graves[0].model.gameObject); graves.RemoveAt(0); }
            Put(new Grave { at = at, left = DayCycle.DayLength, turn = at.x * 57f % 360f });
        }

        /// A little round stone with a flower beside it.
        public void Put(Grave g)
        {
            var t = new GameObject("grave").transform;
            t.SetParent(transform, false);
            t.SetPositionAndRotation(new Vector3(g.at.x, game.finder.GroundY(g.at.x, g.at.z), g.at.z), Quaternion.Euler(0f, g.turn, 0f));
            Village.Piece(t, "stone", MeshKit.Cached("graveStone", b =>
            {
                MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.2f, 0f), new Vector3(8f, 0f, 4f), new Vector3(0.36f, 0.42f, 0.2f)), 10, 7, 0.1f, 4);
                for (int i = 0; i < 6; i++) MeshKit.Sphere(b, MeshKit.TRS(new Vector3(Mathf.Cos(i * 1.05f) * 0.5f, 0.04f, Mathf.Sin(i * 1.05f) * 0.42f), Vector3.zero, new Vector3(0.1f, 0.07f, 0.09f)), 6, 4, 0.2f, i + 1);
            }), CellAssets.part, Color.Lerp(Island.RockColor, Color.white, 0.3f));
            Village.Piece(t, "stalk", MeshKit.Cached("graveStalk", b => MeshKit.Cone(b, MeshKit.TRS(new Vector3(0.28f, 0f, 0.26f), new Vector3(-84f, 0f, 0f), Vector3.one), 5, 0.02f, 0.46f, 0.015f)), CellAssets.part, new Color(0.36f, 0.68f, 0.5f));
            Village.Piece(t, "flower", MeshKit.Cached("graveFlower", b =>
            {
                for (int i = 0; i < 5; i++) MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0.28f + Mathf.Cos(i * 1.257f) * 0.09f, 0.47f, 0.3f + Mathf.Sin(i * 1.257f) * 0.09f), new Vector3(0f, -i * 72f, 0f), new Vector3(0.08f, 0.03f, 0.055f)), 7, 4);
            }), CellAssets.part, new Color(1f, 0.95f, 0.98f));
            Village.Piece(t, "heart", MeshKit.Cached("graveHeart", b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0.28f, 0.49f, 0.3f), Vector3.zero, Vector3.one * 0.05f), 7, 5)), CellAssets.part, new Color(1f, 0.8f, 0.25f));
            g.model = t;
            graves.Add(g);
        }

        void TakeAway(Member m)
        {
            var tribe = m.village.tribe;
            if (tribe != null) game.strangers.Removed(tribe, m);
            bool mine = m.Mine;
            m.village.members.Remove(m);
            game.everyone.Remove(m);
            game.orders.picked.Remove(m);
            m.transform.SetParent(transform, true);
            falling.Add(new Falling { t = m.transform, at = m.Position, turn = m.transform.rotation, scale = m.transform.localScale, height = m.Height });
            if (mine) game.hud.Event("One of your tribe has fallen. A stone and a flower mark the place.", 6f, true);
        }

        void StepFalling(float dt)
        {
            for (int i = falling.Count - 1; i >= 0; i--)
            {
                var f = falling[i];
                f.age += dt;
                // Over on its side, a moment's rest, and then it fades into the grass.
                float over = Mathf.Clamp01(f.age / 0.45f), gone = Mathf.SmoothStep(0f, 1f, (f.age - 1.3f) / (FallTime - 1.3f));
                f.t.SetPositionAndRotation(f.at + Vector3.down * gone * f.height * 0.5f, f.turn * Quaternion.Euler(0f, 0f, 82f * over * over));
                f.t.localScale = f.scale * Mathf.Lerp(1f, 0.25f, gone);
                if (f.age < FallTime) continue;
                game.look.puffs.Burst(f.at, 0.4f, 10, 1.2f, 1f, 0.5f, new Color(1f, 1f, 1f, 0.5f));
                Bury(f.at);
                CellAssets.Kill(f.t.gameObject);
                falling.RemoveAt(i);
            }
            for (int i = graves.Count - 1; i >= 0; i--)
                if ((graves[i].left -= dt) <= 0f) { CellAssets.Kill(graves[i].model.gameObject); graves.RemoveAt(i); }
        }

        /// The end of the moment: whoever died is gone from its tribe; guards look out; is a tribe beaten, or yours?
        public void Step(float dt)
        {
            clock += dt;
            for (int i = 0; i < wait.Length; i++) wait[i] = Mathf.Max(0f, wait[i] - dt);
            foreach (var m in dead) TakeAway(m);
            dead.Clear();
            StepFalling(dt);
            game.orders.picked.RemoveAll(m => !m.Fit);
            if (game.home.members.TrueForAll(m => m.chief && m.Beaten)) { game.Fall(); return; }
            game.strangers.LookForBeggars();
            if (clock < nextLook) return;
            nextLook = clock + 0.4f;
            if (!Danger) return;
            foreach (var m in game.home.members)
            {
                if (m.job != Job.Guard || m.state != Member.State.Working || !m.CanFight || Flat(m.Position, game.home.at) > RaidSight) continue;
                var foe = NextFoe(m);
                if (foe != null) m.Fight(foe);
            }
            // Your pack fights beside them.
            if (game.pack != null)
                foreach (var m in game.pack.members)
                    if (m.state == Member.State.Working && m.CanFight && NextFoe(m) is Member foe && Flat(foe.Position, game.home.at) < RaidSight) m.Fight(foe);
            foreach (var t in game.strangers.tribes)
            {
                if (t.village == null || !t.Angry || t.begging) continue;
                // The whole village comes out when somebody of yours is near.
                var near = Nearest(game.home.members, t.at, NearVillage);
                if (near == null) continue;
                foreach (var m in t.village.members)
                    if (m.state == Member.State.Working && m.CanFight && m.trip == Member.Trip.None) m.Fight(Nearest(game.home.members, m.Position, float.MaxValue));
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// The few who come along with you, each with one of your guns: following, staying, attacking, limping home, and carrying you
    /// home when you are beaten (not all of them may get there).
    public class Squad
    {
        [Serializable]
        public class Mate
        {
            public string name = "";
            public int gun;
            /// From a town you made peace with (it looks like them), and on which island that is.
            public bool town;
            public int isle;
        }

        public enum Order { Follow, Stay, Attack }
        public class Member { public Mate mate; public Soldier soldier; public bool home; public float rest; }

        public const int First = 4, Most = 6;
        public const float LostOne = 0.25f, CarryFor = 3.4f;
        static readonly string[] Names = { "Tuk", "Mirra", "Bobo", "Pell", "Oni", "Zuzu", "Hask", "Lum", "Dodo", "Fenn", "Yara", "Kip", "Moss", "Rilo", "Tamba", "Sesi" };

        readonly Camps camps;
        readonly WarStageGame game;
        readonly Camp group;
        public readonly List<Member> members = new List<Member>();
        public Order order;
        public Soldier target;
        /// You have shot not long ago: they may shoot too.
        public float loose;
        /// Those who carry you now.
        public readonly List<Member> carriers = new List<Member>();
        List<Mate> Saved => game.data.war.squad;
        Vector3 heading = Vector3.forward, lastAt, basis;
        float again;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        Vector3 You => game.player.transform.position;

        public Squad(Camps c)
        {
            camps = c;
            game = c.game;
            group = new Camp { camps = c, side = Side.Yours, index = 7, at = game.startAt, leash = 999f, looks = game.data.creature, style = TribeDress.Home, colour = game.Colour, onFall = Fell, gifts = new string[0] };
            group.root = new GameObject("squad").transform;
            group.root.SetParent(game.transform, false);
            if (!game.data.war.squadMade)
            {
                game.data.war.squadMade = true;
                for (int i = 0; i < First; i++) Saved.Add(new Mate { name = FreeName(), gun = (int)GunType.Pistol });
            }
            foreach (var m in Saved.ToList()) Make(m);
            heading = Quaternion.Euler(0f, game.startFacing, 0f) * Vector3.forward;
            lastAt = basis = game.startAt;
            Posts(game.startAt);
            foreach (var m in members) m.soldier.PutAt(m.soldier.post ?? game.startAt, game.startFacing);
        }

        string FreeName()
        {
            int from = Mathf.Abs(Island.Map) % Names.Length;
            for (int i = 0; i < Names.Length; i++) { var n = Names[(from + i * 5) % Names.Length]; if (!Saved.Exists(s => s.name == n) && !game.data.war.lost.Contains(n)) return n; }
            return "Friend " + (Saved.Count + 1);
        }

        /// Your own gun of this type, or a plain one if you haven't built it.
        GunDesign GunFor(GunType t) => game.data.war.GunOf(t).Finished ? game.data.war.GunOf(t) : GunDesign.Ready(t, game.Colour);

        Member Make(Mate mate)
        {
            var was = (group.looks, group.style, group.colour);
            if (mate.town)
            {
                var from = game.data.war.TownOf(mate.isle);
                (group.looks, group.style, group.colour) = (from.tribe.design, Mathf.Clamp(from.tribe.hut, 0, 3), TribeColours.All[Mathf.Clamp(from.colour, 0, TribeColours.All.Length - 1)]);
            }
            var s = new GameObject(mate.name).AddComponent<Soldier>();
            s.transform.SetParent(group.root, false);
            s.Init(game, group, GunFor((GunType)Mathf.Clamp(mate.gun, 0, 3)), game.startAt, false);
            (group.looks, group.style, group.colour) = was;
            s.called = mate.name;
            group.soldiers.Add(s);
            var m = new Member { mate = mate, soldier = s };
            members.Add(m);
            return m;
        }

        // ---------- Where they should be ----------

        /// A place behind you for each, a little apart. Only looked for anew when you have gone on.
        void Posts() => Posts(You);

        void Posts(Vector3 you)
        {
            var turn = Quaternion.LookRotation(heading);
            int i = 0;
            foreach (var m in members)
            {
                int k = i++;
                if (m.home || m.soldier.limping) continue;
                var off = new Vector3((k % 2 == 0 ? -1f : 1f) * (2.1f + k / 2 * 0.5f), 0f, -2.7f - k / 2 * 2f);
                var p = game.Ground(you + turn * off);
                if (!game.finder.Stands(p) && !game.finder.Snap(p, 4f, out p)) p = you;
                m.soldier.post = p;
            }
        }

        /// Round whom they keep together in a fight.
        public Vector3 Rally(Soldier s) => order == Order.Attack && target != null && target.Able ? target.at : order == Order.Stay ? s.post ?? s.at : You;
        public bool Attacks(Camp c) => order == Order.Attack && target != null && target.camp == c;

        /// Tab: at an enemy you look at: attack; else stay or follow, turn about.
        public void Command()
        {
            Soldier best = null;
            float least = 5f;
            foreach (var s in camps.Hittable)
            {
                if (!s.Able || s.Side == Side.Town && !camps.town.hostile) continue;
                var to = s.Middle - game.player.Eye;
                float off = Vector3.Angle(game.player.Look * Vector3.forward, to);
                if (off < least && to.magnitude < 90f && Soldier.Clear(game, game.player.Eye, s.Middle)) (least, best) = (off, s);
            }
            if (members.All(m => m.home)) { camps.News("Your squad is at home."); return; }
            if (best != null)
            {
                target = best;
                order = Order.Attack;
                int i = 0;
                foreach (var m in members)
                {
                    if (m.home || m.soldier.limping) continue;
                    // From this side, spread out.
                    var from = Quaternion.Euler(0f, (i++ - 1.5f) * 24f, 0f) * Flat(m.soldier.at - best.at).normalized;
                    if (game.finder.Snap(game.Ground(best.at + from * 14f), 6f, out var p)) m.soldier.post = p;
                }
                camps.News("Your squad: attack!");
                return;
            }
            target = null;
            order = order == Order.Follow ? Order.Stay : Order.Follow;
            if (order == Order.Stay) foreach (var m in members) if (!m.home && !m.soldier.limping) m.soldier.post = m.soldier.at;
            if (order == Order.Follow) Posts();
            camps.News(order == Order.Stay ? "Your squad stays here." : "Your squad follows you.");
        }

        // ---------- Every moment ----------

        public void Step(float dt)
        {
            loose -= dt;
            var p = game.player;
            if (game.Carried || game.Sailing) return;
            var gone = Flat(You - lastAt);
            if (gone.magnitude > 0.6f) { heading = Vector3.Slerp(heading, gone.normalized, 0.5f).normalized; lastAt = You; }
            again -= dt;
            if (order == Order.Attack && (target == null || !target.camp.soldiers.Exists(s => s.Able) || target.camp.taken)) { order = Order.Follow; target = null; Posts(); }
            else if (order == Order.Attack && !target.Able) target = target.camp.soldiers.First(s => s.Able);
            if (order == Order.Follow && again <= 0f && (Flat(You - basis).magnitude > 1.2f || members.Exists(m => Able(m) && Flat(m.soldier.at - You).magnitude < 1f)))
            {
                again = 0.3f;
                basis = You;
                Posts();
            }
            bool fight = members.Exists(m => m.soldier.Fighting) || camps.town != null && camps.town.raid != null;
            foreach (var m in members)
            {
                var s = m.soldier;
                if (m.home)
                {
                    // Well again after a while, and with you when you come home.
                    m.rest += dt;
                    if (m.rest > 20f && Flat(You - game.startAt).magnitude < 25f) Back(m);
                    continue;
                }
                s.gunAway = p.gunAway && !fight;
                s.Step(dt);
                MakeWay(s, dt);
                if (s.limping)
                {
                    if (Flat(s.at - game.startAt).magnitude < 5f || s.Away > 45f || s.since > 40f) GoesHome(m);
                    continue;
                }
                // Left far behind, it catches up where you don't see it.
                if (order == Order.Follow && s.mood != Soldier.Mood.Fight && s.Away > 45f) CatchUp(m);
                if (s.Away < 40f) game.look.Tread(s.at, 0.5f);
            }
        }

        /// Not in your face: it steps aside when it stands right before you, or very close. (Near a workbench you may want to look
        /// at one, to give it a gun.)
        void MakeWay(Soldier s, float dt)
        {
            var off = Flat(s.at - You);
            float near = off.magnitude;
            if (near > 8f || dt <= 0f) return;
            Vector3 ahead = Quaternion.Euler(0f, game.player.yaw, 0f) * Vector3.forward, right = Vector3.Cross(Vector3.up, ahead);
            float on = Vector3.Dot(off, ahead), side = Vector3.Dot(off, right);
            var push = Vector3.zero;
            if (near < 2.2f + s.wide * 0.5f) push = near > 0.05f ? off / near : -ahead;
            if (on > 0f && Mathf.Abs(side) < 1.2f + s.wide + 0.2f * on && (camps.Fighting || !game.NearBench(14f))) push += right * (side < 0f ? -1f : 1f);
            if (push == Vector3.zero) return;
            var p = game.Ground(s.at + push.normalized * 4f * dt);
            if (game.finder.Stands(p)) s.at = new Vector3(p.x, game.finder.GroundY(p.x, p.z), p.z);
        }

        static bool Able(Member m) => !m.home && m.soldier.Able;

        void CatchUp(Member m)
        {
            var p = game.player;
            int k = members.IndexOf(m);
            for (int i = 0; i < 8; i++)
            {
                var at = game.Ground(You + Quaternion.Euler(0f, p.yaw + 180f + (k - 1.5f) * 14f + (i + 1) / 2 * (i % 2 == 0 ? 20f : -20f), 0f) * Vector3.forward * (13f + k));
                if (!game.finder.Stands(at) || !game.finder.Straight(at, You) && i < 6) continue;
                m.soldier.PutAt(at, p.yaw);
                return;
            }
        }

        // ---------- Hurt ----------

        /// Beaten, one of yours doesn't fall: it limps home.
        bool Fell(Soldier s)
        {
            s.Limp();
            s.post = game.startAt;
            camps.News(s.called + (game.Overseas ? " is hurt and limps to the boat." : " is hurt and limps home."), true);
            return false;
        }

        void GoesHome(Member m)
        {
            m.home = true;
            m.rest = 0f;
            m.soldier.gameObject.SetActive(false);
            m.soldier.Mark(false);
        }

        /// They all stay at home (for the checks of what you can do alone).
        public void StayHome() { foreach (var m in members) { GoesHome(m); m.rest = float.MinValue; } }

        void Back(Member m)
        {
            m.home = false;
            m.soldier.Again();
            m.soldier.PutAt(game.startAt - heading * 2f, game.startFacing);
            Posts();
        }

        // ---------- On the boat ----------

        /// All of them get on (those at home too), or off again.
        public void Aboard(bool on)
        {
            order = Order.Follow;
            target = null;
            foreach (var m in members)
            {
                m.home = false;
                m.soldier.Again();
                m.soldier.deck = null;
            }
            if (on) return;
            lastAt = basis = game.startAt;
            heading = Quaternion.Euler(0f, game.startFacing, 0f) * Vector3.forward;
            Posts(game.startAt);
            foreach (var m in members) m.soldier.PutAt(m.soldier.post ?? game.startAt, game.startFacing);
        }

        /// Everyone on a place of their own round the mast.
        public void OnBoard(Transform raft, float dt)
        {
            for (int i = 0; i < members.Count; i++)
            {
                var p = raft.TransformPoint(StrangerHuts.Places[1 + i % (StrangerHuts.Places.Length - 1)]);
                members[i].soldier.deck = p.y;
                members[i].soldier.gunAway = true;
                members[i].soldier.CarryAt(p, raft.eulerAngles.y, 0f, dt);
            }
        }

        // ---------- Guns ----------

        /// The one you look at, close by, whom you can give another gun now (near a workbench of yours).
        public Member AtHand => camps.Fighting ? null : game.NearBench(14f) ? members.Where(m => Able(m) && Flat(m.soldier.at - You).magnitude < 9f && Off(m) < 18f).OrderBy(Off).FirstOrDefault() : null;

        /// How far beside the middle of your view it is.
        float Off(Member m) => Vector3.Angle(m.soldier.Middle - game.player.Eye, game.player.Look * Vector3.forward);

        /// The next type that you have built.
        public void Change(Member m)
        {
            for (int i = 1; i <= 4; i++)
            {
                int t = (m.mate.gun + i) % 4;
                if (t == m.mate.gun || !game.data.war.GunOf((GunType)t).Finished) continue;
                m.mate.gun = t;
                m.soldier.Give(GunFor((GunType)t));
                camps.News($"{m.mate.name} has your {GunDesign.NameOf((GunType)t).ToLowerInvariant()} now.");
                game.Save();
                return;
            }
            camps.News("Build other types of guns at the workbench first. Then you can give them away.");
        }

        /// You have changed your guns: theirs are copies.
        public void Refresh() { foreach (var m in members) m.soldier.Give(GunFor((GunType)m.mate.gun)); }

        // ---------- New ones ----------

        /// Somebody new, if there are fewer than four.
        public void New()
        {
            if (Saved.Count >= First) return;
            Add(false);
            camps.News(Saved[Saved.Count - 1].name + " from your village joins your squad.");
        }

        /// Peace: two of the town come along.
        public void Joined()
        {
            var names = new List<string>();
            for (int i = 0; i < 2 && Saved.Count < Most; i++) names.Add(Add(true).mate.name);
            if (names.Count > 0) camps.News(string.Join(" and ", names) + (names.Count > 1 ? " join" : " joins") + " your squad.");
        }

        Member Add(bool town)
        {
            var mate = new Mate { name = FreeName(), town = town, isle = town ? game.data.war.at : 0 };
            Saved.Add(mate);
            var m = Make(mate);
            Posts();
            m.soldier.PutAt(town ? camps.town.chief.at + Vector3.right * 1.2f * (Saved.Count % 2 == 0 ? 1f : -1f) : m.soldier.post ?? You, 0f);
            return m;
        }

        // ---------- Carrying you home ----------

        /// Which of so many are lost on the way: each with 1 in 4, but never all.
        public static List<int> Losses(int many, System.Random dice)
        {
            var lost = new List<int>();
            for (int i = 0; i < many; i++) if (dice.NextDouble() < LostOne) lost.Add(i);
            if (lost.Count == many && many > 0) lost.RemoveAt(dice.Next(many));
            return lost;
        }

        /// You are down: whoever is near picks you up.
        public void PickUp()
        {
            order = Order.Follow;
            target = null;
            carriers.Clear();
            carriers.AddRange(members.Where(m => Able(m) && m.soldier.Away < 60f));
        }

        Vector3 road;

        /// On the last stretch home, with you on your back between them.
        public void Carry(float t, float dt)
        {
            if (t <= dt * 1.5f || road == Vector3.zero)
            {
                road = Vector3.forward;
                float best = float.MinValue;
                for (int i = 0; i < 24; i++)
                {
                    var way = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
                    float good = 0f;
                    for (float d = 1f; d < 8f; d += 1f) if (game.finder.Stands(game.Ground(game.startAt - way * d))) good += 1f;
                    good += 0.5f * Vector3.Dot(way, Quaternion.Euler(0f, game.startFacing + 180f, 0f) * Vector3.forward);
                    if (good > best) (best, road) = (good, way);
                }
            }
            var side = Vector3.Cross(Vector3.up, road);
            var c = game.startAt - road * (6.5f - 1.7f * t);
            for (int i = 0; i < members.Count; i++)
            {
                int k = carriers.IndexOf(members[i]);
                var s = members[i].soldier;
                if (members[i].home) continue;
                if (k < 0 || k > 3) { s.gameObject.SetActive(false); s.Mark(false); continue; }
                s.CarryAt(game.Ground(c + side * ((k % 2 == 0 ? -1f : 1f) * 0.95f) + road * (k < 2 ? 0.75f : -0.75f)), Quaternion.LookRotation(road).eulerAngles.y, 1.7f, dt);
            }
            var eye = game.Ground(c) + Vector3.up * (1.05f + 0.05f * Mathf.Abs(Mathf.Sin(t * 5.2f)));
            game.cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(road) * Quaternion.Euler(-34f + 2f * Mathf.Sin(t * 2.6f), 2f * Mathf.Sin(t * 1.9f), 4f * Mathf.Sin(t * 2.6f)));
            game.cam.fieldOfView = 66f;
        }

        /// At home: who didn't get there is gone for good. The others are well again.
        public List<string> Arrive(System.Random dice)
        {
            var gone = new List<string>();
            var lost = Losses(carriers.Count, dice);
            foreach (int i in lost)
            {
                var m = carriers[i];
                gone.Add(m.mate.name);
                game.data.war.lost.Add(m.mate.name);
                Saved.Remove(m.mate);
                members.Remove(m);
                group.soldiers.Remove(m.soldier);
                m.soldier.Forget();
                CellAssets.Kill(m.soldier.gameObject);
            }
            carriers.Clear();
            order = Order.Follow;
            target = null;
            loose = 0f;
            road = Vector3.zero;
            lastAt = basis = game.startAt;
            heading = Quaternion.Euler(0f, game.startFacing, 0f) * Vector3.forward;
            foreach (var m in members) { m.home = false; m.soldier.Again(); }
            Posts(game.startAt);
            foreach (var m in members) m.soldier.PutAt(m.soldier.post ?? game.startAt, game.startFacing);
            return gone;
        }
    }
}

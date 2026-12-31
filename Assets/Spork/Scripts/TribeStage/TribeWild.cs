using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// The wild creatures of the creature stage, who live on the island still: shy ones and calm ones to hunt, fierce ones who
    /// want to be left alone, and giants, one of which walks to a village now and then and breaks a hut if nobody stops it.
    public class TribeWild : MonoBehaviour
    {
        public const int MostNests = 12, PerNest = 3, Guards = 2;
        /// How near a nest its fierce ones let you come, how far they go after you, and how far a nest is from a landing.
        public const float NestGuard = 13f, NestLeash = 26f, FromStrangers = 24f;
        /// How often a giant comes, how long it stamps before a hut breaks, and how long it tries to get there.
        public const float GiantEvery = 600f, StampTime = 20f, WalkAtMost = 180f;
        public const float GiantHealth = 110f, GiantHit = 2.6f, GiantPace = 0.5f, GiantSight = 14f;
        public const int GiantEats = 10;

        public class Nest { public SpeciesEntry entry; public Village village; }
        public readonly List<Nest> nests = new List<Nest>();
        public readonly List<Member> giants = new List<Member>();

        public enum Doing { None, Coming, Stamping, Leaving }
        public Doing doing;
        /// The giant that is on its way, and to whom (null: to you).
        public Member giant;
        public StrangerTribe visits;
        /// Until the next one comes.
        public float next = GiantEvery;
        float stamped, walked;
        Building target;

        List<(SpeciesEntry entry, Vector3 at, Vector3[] members)> spots;
        List<(SpeciesEntry entry, Vector3 at)> grounds;
        TribeStageGame game;
        System.Random rnd = new System.Random(1);
        float clock, nextLook, nextStamp;

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// Before anything is built: where the creature stage has its nests.
        public void Init(TribeStageGame g)
        {
            game = g;
            (spots, grounds) = Wildlife.Layout(g.island);
        }

        /// They move in: the nests nearest to your village, without the pack's own kind, and with room for the strangers.
        public void Begin(List<SpeciesEntry> pack)
        {
            rnd = new System.Random(unchecked(Island.Map + 5));
            bool Yours(SpeciesEntry e) => pack.Exists(p => p.design.name == e.design.name);
            var free = spots.Where(s => !Yours(s.entry) && !game.strangers.tribes.Exists(t => Flat(t.at, s.at) < FromStrangers) && game.finder.Snap(s.at, 6f, out _)).OrderBy(s => Flat(s.at, game.home.at));
            foreach (var s in free.Take(MostNests))
            {
                var v = Home(s.entry, s.at);
                Wildlife.NestModel(v.transform, s.at, s.entry.design.bodyColor, nests.Count);
                nests.Add(new Nest { entry = s.entry, village = v });
                bool hunted = s.entry.kind != CreatureKind.Fierce;
                for (int k = 0; k < PerNest; k++)
                {
                    var m = game.Join(v, s.entry.design, Job.None, false, SpeciesLibrary.Scale(s.entry.kind));
                    if (!hunted) continue;
                    game.prey.Add(m);
                    game.sites.all.Add(new Worksite { work = Work.Hunt, prey = m, at = v.at });
                }
            }
            game.sites.Sort();
            foreach (var g in grounds.Where(g => !Yours(g.entry)))
            {
                if (!game.finder.Snap(g.at, 15f, out var at)) continue;
                giants.Add(game.Join(Home(g.entry, at), g.entry.design, Job.None, false, SpeciesLibrary.Scale(g.entry.kind)));
            }
        }

        Village Home(SpeciesEntry e, Vector3 at)
        {
            var v = game.NewVillage(e.design.name, at, false);
            v.guests = game;
            v.wild = e;
            return v;
        }

        // ---------- Who fights ----------

        /// A giant is on its way to a village, or at it.
        public bool GiantHere => doing == Doing.Coming || doing == Doing.Stamping;
        public bool GiantAtYou => GiantHere && visits == null;

        /// Can this wild one be fought? (Fierce ones always, a giant while it is out.)
        public bool Enemy(Member m) => m.CanFight && (m.Giant ? m == giant && GiantHere : m.village.wild.kind == CreatureKind.Fierce);

        /// Those your guards and your pack go for by themselves.
        public IEnumerable<Member> Threats
        {
            get
            {
                if (GiantHere && giant.CanFight) yield return giant;
                foreach (var n in nests)
                    if (n.entry.kind == CreatureKind.Fierce)
                        foreach (var m in n.village.members)
                            if (m.state == Member.State.Fighting && m.CanFight) yield return m;
            }
        }

        public bool Danger => GiantAtYou || Threats.Any(m => !m.Giant || Flat(m.Position, game.home.at) < Fights.RaidSight);

        /// Everybody of yours it could go for: your tribe and the pack.
        public IEnumerable<Member> Yours => game.pack == null ? game.home.members : game.home.members.Concat(game.pack.members);

        public void Step(float dt)
        {
            clock += dt;
            StepGiant(dt);
            if (clock < nextLook) return;
            nextLook = clock + 0.4f;
            foreach (var n in nests)
            {
                if (n.entry.kind != CreatureKind.Fierce) continue;
                int busy = n.village.members.Count(m => m.state == Member.State.Fighting);
                foreach (var m in n.village.members)
                {
                    if (busy >= Guards) break;
                    if (m.state != Member.State.Working || !m.CanFight) continue;
                    var who = game.home.members.Where(o => o.CanFight && !o.InDance && Flat(o.Position, n.village.at) < NestGuard).OrderBy(o => Flat(o.Position, m.Position)).FirstOrDefault();
                    if (who == null) break;
                    m.Fight(who);
                    busy++;
                }
            }
        }

        /// A wild one was beaten: it leaves its meat (its hide, for plant eaters), and another one comes after a while. A giant only goes home.
        public void Beaten(Member m)
        {
            if (m.Giant) { DrivenOff(); return; }
            game.look.puffs.Burst(m.Middle, 0.4f, 12, 1.8f, 0.8f, 0.4f, new Color(1f, 1f, 1f, 0.6f));
            game.fights.Drop(TribeDiet.Meat ? Good.Meat : Good.Hide, TribeDiet.Meat ? 6 : 2, m.Position);
            m.GoAway();
        }

        /// Those who were beaten or caught come back in time.
        public void Return(float dt)
        {
            foreach (var n in nests)
                foreach (var m in n.village.members)
                    if (m.Gone && (m.goneFor -= dt) <= 0f) m.Return();
        }

        // ---------- The giant ----------

        /// One sets off now: to this tribe, or to you. False if none can.
        public bool SendGiant(StrangerTribe to = null)
        {
            if (GiantHere) return false;
            var at = to != null ? to.at : game.home.at;
            var who = giants.Where(g => g.CanFight).OrderBy(g => Flat(g.Position, at)).FirstOrDefault();
            if (who == null) return false;
            giant = who;
            visits = to;
            doing = Doing.Coming;
            stamped = walked = 0f;
            giant.health = 1f;
            Aim();
            game.hud.Event(to == null ? "A giant is coming to your village! Pick your fighters and click it to drive it off." : "A giant is on its way to the " + to.Name + ". They would love some help!", 9f, true);
            return true;
        }

        /// Where it wants to go: beside a hut, or to your goods (or a tribe's fire) if there is none.
        void Aim()
        {
            var huts = game.home.buildings.Where(b => b.kind == BuildingKind.Hut && b.Done).ToList();
            target = visits != null || huts.Count == 0 ? null : huts.OrderBy(b => Flat(b.at, giant.Position)).First();
            var at = Goal;
            float gap = (target != null ? Buildings.Of(BuildingKind.Hut).radius : 3f) + giant.Radius * 0.7f;
            var side = giant.Position - at;
            side.y = 0f;
            giant.Order(game.finder.Snap(at + side.normalized * gap, 8f, out var spot) ? spot : at);
        }

        Vector3 Goal => target != null ? target.at : visits != null ? visits.at : game.home.StoreAt;

        void StepGiant(float dt)
        {
            if (doing == Doing.None)
            {
                bool wait = giants.Count == 0 || game.strangers.off || game.hud.tutorial.HoldsStrangers || game.home.members.Count < Strangers.LeaveAlone
                    || game.strangers.Feasting != null || game.strangers.tribes.Exists(t => t.Raiding);
                if (wait) { next = Mathf.Max(next, 20f); return; }
                if ((next -= dt) > 0f) return;
                next = GiantEvery * (0.85f + 0.3f * (float)rnd.NextDouble());
                var others = game.strangers.tribes.FindAll(t => t.Here && !t.Angry);
                SendGiant(others.Count > 0 && rnd.Next(3) == 0 ? others[rnd.Next(others.Count)] : null);
                return;
            }
            if (visits != null && visits.village == null && doing != Doing.Leaving) { GoHome(); return; }
            if (giant.state == Member.State.Fighting) return;
            switch (doing)
            {
                case Doing.Coming:
                    walked += dt;
                    if (walked > WalkAtMost) { GoHome(); return; }
                    if (Flat(giant.Position, Goal) < (target != null ? Buildings.Of(BuildingKind.Hut).radius : 3f) + giant.Radius + 3f) { giant.Stand(); doing = Doing.Stamping; return; }
                    if (!giant.Walking) Aim();
                    return;
                case Doing.Stamping:
                    // (It was led away by a fight, or the hut is gone: back to it, or on to the next.)
                    if (Flat(giant.Position, Goal) > giant.Radius + 9f || target != null && !target.Done) { doing = Doing.Coming; Aim(); return; }
                    giant.Stamp(Goal, dt);
                    stamped += dt;
                    if (clock >= nextStamp)
                    {
                        nextStamp = clock + 1.3f;
                        game.look.puffs.Burst(giant.Position, giant.Radius, 14, 2.6f, 0.9f, 0.7f, LandLook.Dust(giant.Position, 0.5f));
                    }
                    if (stamped < StampTime) return;
                    Break();
                    GoHome();
                    return;
                case Doing.Leaving:
                    walked += dt;
                    if (giant.Walking && walked < WalkAtMost) return;
                    giant.health = 1f;
                    giant.Found();
                    giant = null;
                    doing = Doing.None;
                    return;
            }
        }

        void Break()
        {
            if (visits != null) { game.hud.Event("The giant trampled about at the " + visits.Name + " and went home.", 6f); return; }
            if (target != null) { game.buildings.Break(target); return; }
            int much = Mathf.Min(GiantEats, game.home.Count(Good.Food));
            if (much > 0) game.home.Pay((Good.Food, much));
            game.hud.Event(much > 0 ? "The giant ate " + much + " of your food and went home." : "The giant found nothing to eat and went home.", 6f, true);
        }

        void DrivenOff()
        {
            var to = visits;
            game.look.puffs.Burst(giant.Middle, giant.Radius, 24, 3f, 1f, 0.7f, LandLook.Dust(giant.Position, 0.5f));
            GoHome();
            if (to == null) game.hud.Event("You drove the giant off! It stamps away home.", 7f);
            else game.strangers.GiantGone(to);
        }

        void GoHome()
        {
            doing = Doing.Leaving;
            walked = 0f;
            foreach (var m in Yours) if (m.foe == giant) m.EndFight();
            giant.EndFight();
            giant.health = Mathf.Max(giant.health, 0.05f);
            giant.Order(giant.village.at);
        }

        /// For testing: a giant comes to you at once.
        public void Test()
        {
            if (!SendGiant()) game.hud.Toast("No giant can come now.", 3f);
        }
    }
}

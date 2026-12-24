using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// What you can have of a tribe whose chief begs for mercy.
    public enum Spoils { StayAndPay, Leave, Join }

    /// The other side of the strangers: their anger when they are attacked, their raids, and what becomes of a beaten tribe.
    public partial class Strangers
    {
        /// How long they stay angry after the last blow.
        public const float AngryTime = 180f;
        /// Nobody raids before it has been here this long; then each at most this often, and never two this close together.
        public const float RaidAfter = 300f, RaidEvery = 480f, RaidGap = 240f, RaidPerHeart = 90f;
        public const int FewestRaiders = 2, MostRaiders = 5, RaidTakes = 6, LeaveAlone = 3;
        /// A beaten tribe that stayed brings this much, this often; a young one hatches this often where one is missing.
        public const int Pays = 15;
        public const float PayEvery = 180f, YoungEvery = 120f;
        /// What lies in a tribe's own stores (fruit, wood, stone, shells, meat, hides).
        public static readonly int[] Stores = { 15, 15, 10, 10, 10, 5, 0 };

        /// Since the last raid by anybody.
        public float sinceRaid = 999f;
        /// Nobody raids by itself (for the checks of everything else).
        public bool peaceful;

        public IEnumerable<Member> Raiders => tribes.Where(t => t.village != null).SelectMany(t => t.village.members).Where(m => m.Raiding && m.Fit);

        // ---------- Anger ----------

        /// You attacked them: all their hearts are gone.
        public void War(StrangerTribe t)
        {
            if (!t.CanBeAttacked) return;
            SpoilFeast(t);
            if (!t.Angry)
            {
                End(t);
                t.full = 0f;
                game.hud.Event("The " + t.Name + " are angry!" + (t.hearts > 0 ? " All their hearts are gone." : " Stand together!"), 5f, true);
                t.hearts = 0;
            }
            t.angry = AngryTime;
        }

        /// Somebody of theirs died.
        public void Removed(StrangerTribe t, Member m)
        {
            if (m.Raiding) t.raidLost++;
            int i = t.village.members.IndexOf(m);
            if (t.favour.Ask != Ask.Lost || i < 0) return;
            if (i == t.favour.lost) End(t);
            else if (i < t.favour.lost) t.favour.lost--;
        }

        // ---------- Raids ----------

        void StepRaid(StrangerTribe t, float dt)
        {
            if (t.raid > 0)
            {
                if (t.village.members.Exists(m => m.Raiding)) return;
                game.hud.Event(t.took > 0 ? "The raiders got away with " + t.took + " food." : t.raidLost == t.raid ? "You beat every one of the raiders!" : "The raiders ran home with nothing!", 6f, true);
                t.raid = 0;
                return;
            }
            // (Nobody raids during a feast.)
            if (Feasting != null || game.wild.GiantAtYou) { t.raidIn = Mathf.Max(t.raidIn, 60f); return; }
            if (t.raidIn < 0f) t.raidIn = Mathf.Max(60f, RaidAfter - t.landed) + R() * 150f;
            if (peaceful || t.Full || t.begging) { t.raidIn = Mathf.Max(t.raidIn, 60f); return; }
            // (Never below 0: that would mean it hasn't been chosen yet.)
            t.raidIn = Mathf.Max(0f, t.raidIn - dt);
            if (t.raidIn > 0f || sinceRaid < RaidGap || t.landed < RaidAfter || tribes.Exists(o => o.raid > 0) || game.home.members.Count < LeaveAlone) return;
            if (!StartRaid(t)) t.raidIn = 45f;
        }

        /// Some of them set off for your stores (never the chief). False if too few are free.
        public bool StartRaid(StrangerTribe t)
        {
            if (!t.CanBeAttacked || t.begging || Feasting != null) return false;
            var able = t.village.members.Where(m => !m.chief && m.CanFight && m.state == Member.State.Working).ToList();
            if (able.Count < FewestRaiders) return false;
            int n = Mathf.Min(FewestRaiders + rnd.Next(able.Count - FewestRaiders + 1), MostRaiders);
            for (int i = 0; i < n; i++) able[i].Raid();
            t.raid = n;
            t.took = t.raidLost = 0;
            sinceRaid = 0f;
            t.raidIn = RaidEvery + R() * 240f + t.hearts * RaidPerHeart;
            game.sounds.Raid();
            game.hud.Event("Raiders from the " + t.Name + " are on their way!", 9f, true);
            game.hud.Toast("Raiders! " + n + " of the " + t.Name + " are coming for your food. Pick your fighters and click them!", 9f);
            return true;
        }

        /// A raider is at your store: it takes as much food as it can hold.
        public void Grab(Member m)
        {
            var good = game.home.MostFood;
            int much = Mathf.Min(RaidTakes, game.home.Count(good));
            if (much <= 0 || !game.home.Pay((good, much))) return;
            m.carrying = good;
            m.load = much;
            m.wear.Carry(good);
        }

        /// Somebody is home again from its trip.
        public void Back(Member m)
        {
            if (!m.Raiding || m.load <= 0) return;
            m.village.tribe.stores[(int)m.carrying] += m.load;
            m.village.tribe.took += m.load;
        }

        // ---------- Growing again ----------

        void StepYoung(StrangerTribe t, float dt)
        {
            foreach (var m in t.village.members) if (m.grown < 1f) m.Grow(m.grown + dt / Member.GrowTime);
            if (t.village.members.Count >= t.people || t.Angry || t.begging || t.raid > 0 || t.feast != 0) { t.eggIn = YoungEvery; return; }
            if ((t.eggIn -= dt) > 0f) return;
            t.eggIn = YoungEvery;
            var young = game.Join(t.village, t.entry.design, (Job)(1 + t.village.members.Count % 4));
            young.seed += 131 * (tribes.IndexOf(t) + 1);
            young.Grow(0f);
            game.look.puffs.Burst(young.Position, 0.3f, 10, 1.4f, 0.8f, 0.3f, new Color(1f, 0.95f, 0.8f, 0.8f));
        }

        static readonly Good[] Payment = { Good.Fruit, Good.Wood, Good.Stone, Good.Shell, Good.Meat, Good.Hide, Good.Fish };

        void StepPaying(StrangerTribe t, float dt)
        {
            if ((t.payIn -= dt) > 0f) return;
            var who = t.village.members.FindLast(m => m.CanFight && m.state == Member.State.Working);
            if (who == null) { t.payIn = 5f; return; }
            t.payIn = PayEvery;
            who.Bring(TribeDiet.Kind(Payment[rnd.Next(Payment.Length)]), t.Standing == Standing.Friend ? FriendGives : Pays);
        }

        public void Paid(Member m)
        {
            game.home.Put(m.carrying, m.load);
            game.hud.Event((m.village.tribe.Standing == Standing.Friend ? "Your friends, the " : "The ") + m.village.title + (m.village.tribe.Standing == Standing.Friend ? "," : "") + " bring you " + m.load + " " + Name(m.carrying) + ".", 5f);
        }

        // ---------- Mercy ----------

        /// A chief that is beaten, with nobody left to fight for it, begs for mercy.
        public void LookForBeggars()
        {
            foreach (var t in tribes)
            {
                if (!t.CanBeAttacked || t.begging || t.village.Chief is not Member chief || !chief.Beaten
                    // (At a feast it is about the guests; those at home don't count.)
                    || t.village.members.Exists(m => !m.chief && m.grown >= 1f && m.Fit && (t.feast == 0 || m.Guest))) continue;
                t.feast = 0;
                foreach (var m in t.village.members) if (!m.chief) m.LeaveFeast();
                t.begging = true;
                foreach (var m in game.home.members) if (m.assault == t || m.foe != null && m.foe.village == t.village) m.EndFight();
                chief.Rest(Member.RestTime);
                game.hud.fight.Beg(t);
                return;
            }
        }

        /// You decided what becomes of them.
        public void Settle(StrangerTribe t, Spoils choice)
        {
            if (!t.begging) return;
            t.begging = false;
            t.angry = 0f;
            t.hearts = 0;
            t.full = 0f;
            End(t);
            var v = t.village;
            var chief = v.Chief;
            switch (choice)
            {
                case Spoils.StayAndPay:
                    t.standing = (int)Standing.PaysYou;
                    t.payIn = PayEvery;
                    t.eggIn = YoungEvery;
                    chief.Well();
                    game.hud.Event("The " + t.Name + " stay, and bring you " + Pays + " of something every " + PayEvery / 60f + " minutes.", 8f);
                    break;
                case Spoils.Leave:
                    t.standing = (int)Standing.Left;
                    t.clock = 0f;
                    var had = Stores.Zip(t.stores, (a, b) => a + b).ToArray();
                    for (int i = 0; i < had.Length; i++) game.home.Put((Good)i, had[i]);
                    foreach (var m in v.members) { m.Well(); m.Board(true); }
                    TakeDown(t);
                    game.hud.Event("The " + t.Name + " sail away. Everything in their stores is yours!", 8f);
                    break;
                default:
                    t.standing = (int)Standing.JoinedYou;
                    chief.MoveTo(game.home);
                    foreach (var m in v.members.Where(m => m.Fit).ToList())
                        if (game.home.members.Count + game.home.eggs.Count < game.home.Beds) m.MoveTo(game.home);
                    TakeDown(t);
                    game.RemoveVillage(v);
                    t.village = null;
                    if (t.raft != null) CellAssets.Kill(t.raft.gameObject);
                    t.raft = null;
                    game.hud.Event("The chief of the " + t.Name + " is one of your tribe now. Give it a job!", 8f);
                    break;
            }
            game.autoSave.Soon();
        }

        /// Their huts come down.
        void TakeDown(StrangerTribe t)
        {
            foreach (var h in t.huts)
            {
                var at = new Vector2(h.x, h.z);
                game.island.obstacles.RemoveAll(o => o.at == at);
                game.finder.Changed(h, StrangerHuts.Radius + 2f);
                game.look.puffs.Burst(h, StrangerHuts.Radius, 16, 1.8f, 1.2f, 0.7f, LandLook.Dust(h, 0.5f));
            }
            foreach (var m in t.models) if (m != null) CellAssets.Kill(m.gameObject);
            t.huts.Clear();
            t.models.Clear();
        }

        void StepLeaving(StrangerTribe t)
        {
            if (t.village == null) return;
            PutRaft(t, 1f - Mathf.Clamp01(t.clock / SailTime));
            // (With its nose to the sea.)
            t.raft.Rotate(0f, 180f, 0f);
            Aboard(t);
            game.sounds.Rafting(t.raft.position);
            if (t.clock < SailTime) return;
            game.RemoveVillage(t.village);
            t.village = null;
            CellAssets.Kill(t.raft.gameObject);
            t.raft = null;
        }

        /// The same four tribes as if none of it had happened: nobody has come yet.
        public List<StrangerTribe> AsNew() => tribes.Select((t, i) => new StrangerTribe { entry = t.entry.Clone(), landing = t.landing, at = t.at, people = FirstPeople + i, colour = t.colour }).ToList();
    }
}

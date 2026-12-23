using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// How far a feast is. (Saved as a number.)
    public enum FeastPart { None, Coming, Eating, Trap }
    /// What guests do who are up to something. (Saved as numbers.)
    public enum FeastSign { Whisper, Spear, YoungAtHome, FullBowls, Stare }

    /// The feast: a tribe that gave you all its hearts comes to eat and dance, and is your friend for good; or it isn't, and it
    /// was a trap. Whoever looks closely can tell before.
    public partial class Strangers
    {
        public const int FeastFood = 30, FriendGives = 10;
        /// How long it lasts, and how much of that they eat before they dance.
        public const float FeastTime = 40f, EatFor = 22f;
        /// How often it is a trap, and how often honest guests look a little odd all the same.
        public const float TrapChance = 0.25f, OddChance = 0.2f;
        /// Yours sit down when the first guest is this near; they stop waiting for the last ones after this long.
        public const float CallWithin = 32f, WaitForLast = 25f, WaitAtMost = 240f;
        /// Nobody of yours standing within this: you lost.
        public const float LostWithin = 30f;
        const float WhisperTime = 2.8f, WhisperEvery = 7f;

        /// For the checks and the test words: is the next one a trap? (Null: it is drawn.)
        public bool? nextTrap;

        public StrangerTribe Feasting => tribes.Find(t => t.feast != 0);
        public FeastPart Part => (FeastPart)(Feasting?.feast ?? 0);
        public bool Trap => Part == FeastPart.Trap;
        public Building FeastPlace => game.home?.buildings.Find(b => b.kind == BuildingKind.Feast && b.Done);
        public Vector3 FeastAt => FeastPlace != null ? FeastPlace.at : game.home.at;
        public IEnumerable<Member> Guests => Feasting?.village?.members.Where(m => m.Guest) ?? Enumerable.Empty<Member>();
        public bool EatingTime => Part == FeastPart.Eating && Feasting.feastClock < EatFor;
        public bool DancingTime => Part == FeastPart.Eating && Feasting.feastClock >= EatFor;
        /// The guests are near or here: yours sit down with them.
        public bool Hosting { get; private set; }

        // ---------- Inviting ----------

        /// Why they can't be asked now, or null if they can.
        public string NoFeast(StrangerTribe t)
        {
            var info = Buildings.Of(BuildingKind.Feast);
            int food = game.home.Count(Good.Food);
            return t.Standing != Standing.Stranger || t.village == null ? "They don't need to be asked any more."
                : !t.Full ? "They have to give you all four hearts first."
                : t.Angry || t.begging ? "They are not in the mood for a feast."
                : Feasting != null ? "There is a feast already."
                : FeastPlace == null ? (game.home.buildings.Exists(b => b.kind == BuildingKind.Feast) ? "The feast ground isn't finished yet." : "Build a feast ground first: " + info.Costs + ".")
                : tribes.Exists(o => o.Raiding) ? "Not while there are raiders about!"
                : !t.village.Chief.Fit ? "Their chief isn't well enough yet."
                : food < FeastFood ? "A feast takes " + FeastFood + " food. You have " + food + "."
                : null;
        }

        /// They are asked, and set off. What they are up to is drawn now.
        public bool Invite(StrangerTribe t)
        {
            if (NoFeast(t) != null || !game.home.Pay((Good.Food, FeastFood))) return false;
            End(t);
            Draw(t);
            t.feast = (int)FeastPart.Coming;
            t.feastClock = 0f;
            t.raidIn = RaidEvery;
            SetOff(t);
            game.hud.Event("The " + t.Name + " are coming to your feast! Watch them on their way. Does anything look odd?", 8f);
            return true;
        }

        /// Whether they mean to betray you, and what gives them away (or only looks odd).
        public void Draw(StrangerTribe t)
        {
            t.betrays = nextTrap ?? R() < TrapChance;
            nextTrap = null;
            var can = new List<FeastSign> { FeastSign.Whisper, FeastSign.Spear, FeastSign.FullBowls, FeastSign.Stare };
            if (t.village.members.Exists(m => m.grown < 1f)) can.Add(FeastSign.YoungAtHome);
            t.signs.Clear();
            int show = t.betrays ? 2 : R() < OddChance ? 1 : 0;
            for (int i = 0; i < show; i++)
            {
                var s = can[rnd.Next(can.Count)];
                can.Remove(s);
                t.signs.Add((int)s);
            }
        }

        /// Everybody who comes sets off (or carries on, after loading).
        void SetOff(StrangerTribe t)
        {
            Hosting = false;
            firstHere = 0f;
            nextWhisper = 4f;
            int i = 0;
            foreach (var m in t.village.members)
                if (m.CanFight || m.Fit && m.grown < 1f && !Shows(t, FeastSign.YoungAtHome)) m.ToFeast(i++ * 0.7f);
        }

        // ---------- Signs ----------

        static bool Shows(StrangerTribe t, FeastSign s) => t != null && t.signs.Contains((int)s);
        List<Member> GrownUps(StrangerTribe t) => t.village.members.FindAll(m => !m.chief && m.grown >= 1f);
        public bool HidesSpear(Member m) => Shows(m.village.tribe, FeastSign.Spear) && GrownUps(m.village.tribe).FirstOrDefault() == m;
        /// It stands looking at your store while the others eat.
        public bool Stares(Member m) => EatingTime && Shows(m.village.tribe, FeastSign.Stare) && GrownUps(m.village.tribe).LastOrDefault() == m;
        public bool Eats(Member m) => EatingTime && !Shows(m.village.tribe, FeastSign.FullBowls);

        /// The two that have their heads together now (null: nobody).
        public (Member a, Member b)? Whispering { get; private set; }
        float whisperLeft, nextWhisper;

        void StepWhisper(StrangerTribe t, float dt)
        {
            if (Whispering != null && ((whisperLeft -= dt) <= 0f || t.feast != (int)FeastPart.Coming)) Whispering = null;
            if (t.feast != (int)FeastPart.Coming || !Shows(t, FeastSign.Whisper) || t.feastClock < nextWhisper) return;
            nextWhisper = t.feastClock + WhisperEvery;
            var walking = Guests.Where(m => m.Walking && m.grown >= 1f).ToList();
            // The two that are nearest to each other.
            Member a = null, b = null;
            float near = 7f;
            foreach (var x in walking) foreach (var y in walking) if (x != y && Flat(x.Position, y.Position) is var d && d < near) (near, a, b) = (d, x, y);
            if (a == null) return;
            a.Whisper(b, WhisperTime);
            b.Whisper(a, WhisperTime);
            Whispering = (a, b);
            whisperLeft = WhisperTime;
        }

        // ---------- Places ----------

        Vector3 Place(float a, float r)
        {
            var c = FeastAt;
            var p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
            return game.finder.Snap(p, 2.5f, out var spot) ? spot : c;
        }

        public Vector3 GuestSeat(Member m)
        {
            int n = Mathf.Max(5, m.village.members.Count);
            return Place(m.village.members.IndexOf(m) * Mathf.PI * 2f / n, FeastGround.GuestRing);
        }

        public Vector3 HostSeat(Member m)
        {
            int n = Mathf.Max(8, game.home.members.Count);
            return Place((game.home.members.IndexOf(m) + 0.5f) * Mathf.PI * 2f / n, FeastGround.HostRing);
        }

        /// A few steps from your goods.
        public Vector3 StareSpot(Member m)
        {
            var store = game.home.StoreAt;
            var d = FeastAt - store;
            d.y = 0f;
            return game.finder.Snap(store + d.normalized * Mathf.Min(d.magnitude * 0.5f, 6f), 5f, out var spot) ? spot : GuestSeat(m);
        }

        /// Does this one dance now? (At the end of a feast, by its fire.)
        public bool Dances(Member m) => DancingTime && (m.Guest || m.Mine && m.job != Job.Guard && Hosting) && Flat(m.Position, FeastAt) < FeastGround.HostRing + 2.5f;

        // ---------- The feast ----------

        float firstHere;

        void StepFeast(StrangerTribe t, float dt)
        {
            if (t.feast == 0) return;
            t.feastClock += dt;
            StepWhisper(t, dt);
            var guests = Guests.ToList();
            switch ((FeastPart)t.feast)
            {
                case FeastPart.Coming:
                    if (!Hosting && guests.Exists(m => Flat(m.Position, FeastAt) < CallWithin)) Call();
                    int here = guests.Count(m => Flat(m.Position, FeastAt) < FeastGround.HostRing + 1.5f);
                    if (here > 0) firstHere += dt;
                    if (here < guests.Count && firstHere < WaitForLast && t.feastClock < WaitAtMost) return;
                    if (here == 0) { CallOff(t); return; }
                    t.feast = (int)FeastPart.Eating;
                    t.feastClock = 0f;
                    if (!Hosting) Call();
                    game.hud.Event("The feast begins! Everybody eats, and then they dance.", 6f);
                    break;
                case FeastPart.Eating:
                    if (!Hosting) Call();
                    if (t.feastClock < FeastTime) return;
                    if (t.betrays) Spring(t);
                    else Befriend(t);
                    break;
                default:
                    if (t.feastClock < 2f) return;
                    // (With every guest gone and their chief on its knees it begs: see LookForBeggars.)
                    if (guests.Count == 0) { if (!t.village.Chief.Beaten) t.feast = 0; return; }
                    if (!game.home.members.Exists(m => m.CanFight && Flat(m.Position, FeastAt) < LostWithin)) Rob(t);
                    break;
            }
        }

        /// Yours come and sit down.
        void Call()
        {
            Hosting = true;
            foreach (var m in game.home.members) m.CallToFeast();
        }

        void CallOff(StrangerTribe t)
        {
            t.feast = 0;
            game.home.Put(Good.Fruit, FeastFood);
            foreach (var m in Guests.Concat(t.village.members).Distinct().ToList()) m.LeaveFeast();
            game.hud.Event("The " + t.Name + " couldn't find the way to your feast. The food is back in your store.", 7f);
        }

        /// Friends for good.
        void Befriend(StrangerTribe t)
        {
            t.feast = 0;
            t.standing = (int)Standing.Friend;
            t.friends = 0f;
            t.payIn = PayEvery;
            t.full = 0f;
            foreach (var m in t.village.members)
            {
                if (Flat(m.Position, FeastAt) < 12f) game.hud.strangers.Love(m);
                m.LeaveFeast();
            }
            foreach (var m in game.home.members) if (Flat(m.Position, FeastAt) < 12f) game.hud.strangers.Love(m);
            game.hud.Event("What a feast! You and the " + t.Name + " are friends for good. A path grows between your villages.", 9f);
            game.autoSave.Soon();
        }

        /// It was a trap!
        void Spring(StrangerTribe t)
        {
            t.feast = (int)FeastPart.Trap;
            t.feastClock = 0f;
            t.hearts = 0;
            t.full = 0f;
            t.angry = AngryTime;
            game.sounds.Betray(FeastAt);
            game.hud.Event("The " + t.Name + " betrayed you at the feast!", 8f, true);
            game.hud.Toast("The dancing stops. It's a trap! Fight for your village!", 8f);
            var guests = Guests.Where(m => m.CanFight).ToList();
            foreach (var m in guests)
            {
                m.wear.Show(m.job);
                game.look.puffs.Burst(m.Position, m.Radius, 7, 2f, 0.6f, 0.35f, LandLook.Dust(m.Position, 0.5f));
            }
            foreach (var m in game.home.members)
            {
                if (!m.CanFight || Flat(m.Position, FeastAt) > (m.job == Job.Guard ? Fights.RaidSight : 14f)) continue;
                var foe = guests.OrderBy(g => Flat(g.Position, m.Position)).FirstOrDefault();
                if (foe != null) m.Fight(foe);
            }
        }

        /// Nobody of yours is left standing there: they take half of everything and go home.
        void Rob(StrangerTribe t)
        {
            t.feast = 0;
            var took = new List<Good>();
            for (int i = 0; i < Village.Kinds; i++)
            {
                int half = game.home.Count((Good)i) / 2;
                if (half == 0 || !game.home.Pay(((Good)i, half))) continue;
                t.stores[i] += half;
                took.Add((Good)i);
            }
            int n = 0;
            foreach (var m in t.village.members.Where(m => m.trip == Member.Trip.Feast).ToList())
            {
                m.LeaveFeast();
                if (took.Count > 0) m.wear.Carry(took[n++ % took.Count]);
            }
            game.hud.Event("You lost the fight. The " + t.Name + " take half of everything you have, and go home.", 9f, true);
            game.autoSave.Soon();
        }

        /// You hit your guests. Those who came as friends run home; the others only waited for it.
        void SpoilFeast(StrangerTribe t)
        {
            if (t.feast == 0 || t.feast == (int)FeastPart.Trap) return;
            if (t.betrays) { Spring(t); return; }
            t.feast = 0;
            foreach (var m in t.village.members) m.LeaveFeast();
        }

        // ---------- What lies there ----------

        Transform spread, feastFlames;
        readonly List<(Member who, Transform bowl, Transform helping)> bowls = new List<(Member, Transform, Transform)>();
        public int BowlsShown => bowls.Count;
        /// How full a guest's bowl is, 0..1.
        public float BowlOf(Member m) => bowls.Find(b => b.who == m).helping is Transform h ? h.localScale.x : 0f;
        /// The light of the feast's fire (null: it doesn't burn).
        public Vector3? FeastFire => feastFlames != null ? FeastAt + Vector3.up * 1.6f : (Vector3?)null;

        void StepSpread()
        {
            var t = Feasting;
            if (t == null || FeastPlace == null)
            {
                Hosting = false;
                Whispering = null;
                if (spread == null) return;
                CellAssets.Kill(spread.gameObject);
                CellAssets.Kill(feastFlames.gameObject);
                spread = feastFlames = null;
                bowls.Clear();
                return;
            }
            if (spread == null)
            {
                spread = FeastGround.Food(FeastPlace.model);
                feastFlames = Firelight.Flames(FeastPlace.model);
            }
            Firelight.Flicker(feastFlames, clock, 0.75f);
            float eaten = t.feast == (int)FeastPart.Eating ? Mathf.Clamp01(t.feastClock / EatFor) : t.feast == (int)FeastPart.Trap ? 1f : 0f;
            foreach (Transform s in spread) if (s.name == "table") s.localScale = Vector3.one * (0.62f * Mathf.Lerp(1f, 0.45f, eaten));
            if (bowls.Count == 0 && t.feast == (int)FeastPart.Eating)
                foreach (var m in Guests)
                {
                    Vector3 seat = GuestSeat(m), at = seat + (FeastAt - seat).normalized * 0.75f;
                    at.y = Island.Height(at.x, at.z) + 0.01f;
                    var bowl = FeastGround.BowlAt(spread, at);
                    bowls.Add((m, bowl, bowl.Find("helping")));
                }
            float left = Shows(t, FeastSign.FullBowls) ? 1f : Mathf.Max(0.02f, 1f - eaten);
            foreach (var b in bowls) b.helping.localScale = Vector3.one * left;
        }

        /// What there is to say about a feast on the "What next?" sign, or null.
        string FeastGoal()
        {
            var t = Feasting;
            if (t != null)
                return Part switch
                {
                    FeastPart.Coming => "The " + t.Name + " are on their way to your feast. Watch them closely: does anything look odd?",
                    FeastPart.Eating => "The feast! If it all looks fine, enjoy it. If something looks odd, keep your guards near.",
                    _ => "It's a trap! Pick your fighters and use their tricks!",
                };
            t = tribes.Find(o => o.Full && o.Standing == Standing.Stranger);
            if (t == null) return null;
            var why = NoFeast(t);
            return why == null ? "The " + t.Name + " love your tribe! Click their sign at the top and invite them to a feast." : "Ask the " + t.Name + " to a feast. " + why;
        }

        /// For testing: the newest tribe is at your door at once, whatever it costs.
        public void TestFeast(bool trap)
        {
            var t = tribes.FindLast(o => o.CanBeAttacked && !o.begging);
            if (t == null) { game.hud.Toast("Nobody is here yet. (Type " + TribeStageGame.LevelCode + " to bring strangers.)", 4f); return; }
            if (Feasting != null) return;
            if (FeastPlace == null)
            {
                var half = game.home.buildings.Find(b => b.kind == BuildingKind.Feast);
                if (half == null && game.buildings.Room(BuildingKind.Feast) is Vector3 room) half = game.buildings.Put(BuildingKind.Feast, room, room, 0f);
                if (half == null) { game.hud.Toast("There is no room for a feast ground.", 4f); return; }
                game.buildings.Raise(half, 999f);
                game.home.Finished(half, false);
            }
            t.hearts = Hearts;
            t.angry = 0f;
            game.home.Put(Good.Fruit, FeastFood);
            nextTrap = trap;
            if (!Invite(t)) game.hud.Toast(NoFeast(t) ?? "Not now.", 4f);
        }
    }
}

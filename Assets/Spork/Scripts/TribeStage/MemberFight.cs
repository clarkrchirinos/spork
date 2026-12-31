using Spork.Creature;
using Spork.Cell;
using UnityEngine;

namespace Spork.TribeStage
{
    /// A member in a fight: how strong it is, going after somebody, being hit, and what happens when it is beaten. Also the
    /// trips members of other tribes make to your village: to raid it, or to bring what they owe you.
    public partial class Member
    {
        /// Why a stranger is on its way to your village.
        public enum Trip { None, Raid, Pay, Feast, Visit }

        /// How much one can take (times its size; a chief more), and how hard it hits without any parts to fight with.
        public const float BaseHealth = 16f, ChiefHealth = 1.6f, BaseHit = 1f, HitPerAttack = 0.5f;
        public const float GuardHit = 1.3f, ChiefHit = 1.5f, CryHit = 1.5f, ChargeHit = 3f, HungryHit = 0.5f;
        /// What is left of a hit: for a guard once shields are known, and for anybody with its shield up.
        public const float GuardTakes = 2f / 3f, ShieldTakes = 0.5f;
        /// A beaten chief is well again after this long. A little hurt heals by itself, this much a second by a fire or elsewhere.
        public const float RestTime = 90f, HealByFire = 1f / 45f, HealElse = 1f / 150f, HealAfter = 5f;
        /// Strangers don't chase anybody further from their fire than this.
        public const float ChaseFrom = 50f;
        const float LimpTime = 45f, GrabTime = 1.6f, FoeLook = 0.5f;

        /// What is left of its health, 0..1.
        public float health = 1f;
        /// Whom it is fighting, and the tribe it was sent to attack.
        public Member foe;
        public StrangerTribe assault;
        /// You sent it to fight this one, so it doesn't give up by itself.
        public bool told;
        /// Nobody goes for a giant by itself when hurt more than this, and it backs off when it is hurt badly.
        public const float Brave = 0.7f, BackOff = 0.4f;
        public Trip trip;
        /// On its way back from a trip.
        public bool returning;
        /// Until a beaten chief is well again (seconds).
        public float resting;
        /// How much longer the war cry, the shield and the charge last.
        public float cry, shield, charge;
        /// It was a chief once, of a tribe that joined yours: as strong as ever, but it can die now.
        public bool strong;
        float hurtAt = -99f, nextFoe, limped;
        Vector3 knock;

        TribeStageGame Game => village.game != null ? village.game : village.guests;
        public bool Mine => village.game != null;
        public bool Beaten => state == State.Limping || state == State.Healing;
        /// Up and about: it can be sent, and it can be hit.
        public bool Fit => !Beaten && state != State.Dead && !Gone;
        public bool CanFight => Fit && grown >= 1f && !aboard && !lost;
        public bool Raiding => trip == Trip.Raid;
        public float MaxHealth => Giant ? TribeWild.GiantHealth : BaseHealth * size * (chief || strong ? ChiefHealth : 1f);
        bool UsesSling => village.Uses(Idea.Slings) && (job == Job.Guard || job == Job.Hunter);

        /// How hard it hits: its parts, its job, and what the tribe knows.
        public float Hit => Giant ? TribeWild.GiantHit : (BaseHit + HitPerAttack * stats.Attack) * (job == Job.Guard ? GuardHit : 1f) * (chief || strong ? ChiefHit : 1f)
            * (village.Uses(Idea.Spears) ? SpearHit : 1f) * (cry > 0f ? CryHit : 1f) * (village.Hungry ? HungryHit : 1f);

        /// How fast it goes, as a share of its speed.
        float Haste => (InParty ? 2.2f : 1f) * (state switch
        {
            State.Ordered => 1f,
            State.Fighting => 1f,
            State.Away => load > 0 ? 0.8f : 1f,
            State.Limping => 0.4f,
            _ => task != Task.None ? WorkWalk : StrollPace,
        }) * (charge > 0f ? 1.7f : 1f) * (shield > 0f ? 0.55f : 1f) * (Giant ? TribeWild.GiantPace : fleeing > 0f ? FleePace : 1f);

        // ---------- Going for somebody ----------

        /// It goes for this one now. by: the tribe it is sent to attack (it goes on to the next of them).
        public void Fight(Member other, StrangerTribe by = null)
        {
            if (!CanFight) return;
            if (by != null) assault = by;
            foe = other;
            if (state == State.Fighting) return;
            Leave();
            Stop();
            state = State.Fighting;
            workClock = StrikeTime * 0.5f;
            chase = 0f;
            nextFoe = nextLook = 0f;
        }

        /// The fight is over for it: back to its job, or on with its trip.
        public void EndFight()
        {
            if (state != State.Fighting) return;
            foe = null;
            assault = null;
            told = false;
            charge = 0f;
            body.armReach = 0f;
            Stop();
            restUntil = clock + 0.6f;
            state = State.Working;
            if (trip != Trip.None) Travel(returning);
            else if (chief && Mine) state = State.Ordered;
        }

        void StepFight(float dt)
        {
            if (!Mine && !Giant && trip == Trip.None && Flat(Position, village.at) > (Wild ? TribeWild.NestLeash : ChaseFrom)) { EndFight(); return; }
            if (foe != null && foe.Giant && !told && health < BackOff) { EndFight(); return; }
            // (A giant lets go of whoever lets go of it.)
            bool lost = foe == null || !foe.CanFight || foe.Wild && !Game.wild.Enemy(foe) || Giant && foe.foe != this;
            if (lost || clock >= nextFoe)
            {
                nextFoe = clock + FoeLook;
                var next = Game.fights.NextFoe(this);
                if (lost) foe = next;
                // (Somebody a good deal nearer goes first.)
                else if (next != null && Flat(Position, next.Position) < Flat(Position, foe.Position) - 2f) foe = next;
                if (foe == null) { EndFight(); return; }
            }
            float gap = Flat(Position, foe.Position), close = Radius + foe.Radius + 0.8f, reach = UsesSling && charge <= 0f ? Mathf.Max(close, SlingReach) : close;
            if (gap < reach)
            {
                Stop();
                chase = 0f;
                Face(foe.Position, dt);
                Swing(dt);
                workClock += dt;
                if (workClock < StrikeTime && charge <= 0f) return;
                workClock = 0f;
                Strike(gap > close);
                return;
            }
            chase += dt;
            if (chase > ChaseTime) { EndFight(); return; }
            Chase(foe.Position, gap);
        }

        /// Straight at somebody who is near with nothing between; otherwise the way round.
        void Chase(Vector3 to, float gap)
        {
            if (clock < nextLook) return;
            nextLook = clock + (gap < 14f ? 0.3f : 1f);
            if (gap < 14f && finder.Straight(Position, to))
            {
                way.Clear();
                way.Add(to);
                goal = to;
                corner = stuckTimes = 0;
                WantsWay = false;
            }
            else if (!WantsWay && (!Walking || Flat(goal, to) > 3f) && finder.Snap(to, 4f, out var spot)) GoTo(spot);
        }

        void Strike(bool far)
        {
            var other = foe;
            float hard = Hit;
            bool charged = charge > 0f;
            if (charged) hard *= ChargeHit;
            charge = 0f;
            var d = other.Position - Position;
            d.y = 0f;
            d = d.sqrMagnitude < 1e-4f ? transform.forward : d.normalized;
            body.MouthVisual?.Act(clock);
            if (far) village.Throw(Middle, other.Middle);
            else knock += d * 1.6f;
            float spikes = other.stats.spikes;
            other.TakeHit(hard, this, d * (charged ? 9f : far ? 0.8f : 1.8f));
            // Back spikes hurt whoever comes that close.
            if (!far && spikes > 0f) TakeHit(0.3f * spikes, null, Vector3.zero);
        }

        // ---------- Being hit ----------

        static bool OnYourSide(Member m) => m.village == m.Game.home || m.Ally;

        /// Hit by somebody (null: by its own fault). It fights back, unless it is busy doing what you told it.
        public void TakeHit(float hard, Member by, Vector3 push)
        {
            if (!Fit) return;
            // (Your people and your friends, hit by anybody else.)
            if (by != null && OnYourSide(this) && !OnYourSide(by)) hard *= Spork.Menu.GameSettings.Hurts;
            if (shield > 0f) hard *= ShieldTakes;
            if (job == Job.Guard && village.Knows(Idea.Shields)) hard *= GuardTakes;
            health = Mathf.Max(0f, health - hard / MaxHealth);
            hurtAt = clock;
            knock += push;
            Game.fights.Hurt(this, by);
            if (health <= 0f)
            {
                if (Wild) Game.wild.Beaten(this);
                else if (chief || Ally) Limp();
                else Die();
                return;
            }
            // (Honest guests don't fight in your village.)
            if (by == null || !CanFight || state == State.Fighting || Guest && !Game.strangers.Trap) return;
            if (by.Giant && health < BackOff) return;
            if (Giant || state == State.Working || state == State.Ordered && task == Task.None && !Walking || state == State.Away && !returning) Fight(by);
        }

        void Die()
        {
            Game.fights.Died(this);
            state = State.Dead;
            foe = null;
            assault = null;
            Leave();
            Stop();
            velocity = Vector3.zero;
        }

        /// A beaten chief limps to the fire.
        void Limp()
        {
            Game.fights.Beat(this);
            foe = null;
            assault = null;
            trip = Trip.None;
            cry = shield = charge = 0f;
            Leave();
            state = State.Limping;
            resting = RestTime;
            limped = 0f;
            GoTo(village.Seat(this, out var seat) ? seat : village.at);
        }

        /// It lies by the fire until it is well again (this many seconds).
        public void Rest(float secs)
        {
            Leave();
            Stop();
            state = State.Healing;
            resting = secs;
            health = Mathf.Clamp01(1f - secs / RestTime);
        }

        void StepBeaten(float dt)
        {
            if (state == State.Limping)
            {
                limped += dt;
                if (Walking && limped < LimpTime) return;
                Rest(RestTime);
            }
            resting -= dt;
            health = Mathf.Clamp01(1f - resting / RestTime);
            // (Its head hangs low.)
            transform.rotation = Quaternion.Euler(14f, transform.eulerAngles.y, 0f);
            if (resting <= 0f) Well();
        }

        /// On its feet again.
        public void Well()
        {
            resting = 0f;
            health = 1f;
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            state = chief && Mine ? State.Ordered : State.Working;
            restUntil = clock + 1f;
            if (chief && Mine) Game.hud.Event("Your chief is well again!", 5f);
        }

        void StepHealth(float dt)
        {
            cry -= dt;
            charge -= dt;
            knock *= Mathf.Exp(-9f * dt);
            if (shield > 0f && (shield -= dt) <= 0f) wear.Show(job);
            if (health >= 1f || !Fit || state == State.Fighting || clock - hurtAt < HealAfter) return;
            bool warm = Flat(Position, village.at) < 12f;
            health = Mathf.Min(1f, health + dt * (warm ? HealByFire * (village.Night && village.Knows(Idea.FireDance) ? 2f : 1f) : HealElse));
        }

        // ---------- To your village and back ----------

        /// Off to raid your village.
        public void Raid()
        {
            Leave();
            trip = Trip.Raid;
            Travel(false);
        }

        /// Off to bring you this.
        public void Bring(Good good, int much)
        {
            Leave();
            trip = Trip.Pay;
            carrying = good;
            load = much;
            wear.Carry(good);
            Travel(false);
        }

        void Travel(bool back)
        {
            state = State.Away;
            returning = back;
            tries = 0;
            workClock = crowd = 0f;
            GoTo(back ? village.Seat(this, out var seat) ? seat : village.at : trip == Trip.Feast ? Position : trip == Trip.Visit ? VisitSpot() : Game.home.StoreSpot(this));
        }

        void StepTrip(float dt)
        {
            if (Guest) { StepGuest(dt); return; }
            if (trip == Trip.None) { state = State.Working; return; }
            if (trip == Trip.Visit) { StepVisit(dt); return; }
            var home = Game.home;
            if (Walking)
            {
                if (returning || !Crowded(home, dt)) return;
                Stop();
            }
            if (returning)
            {
                if (Flat(Position, village.at) > 16f && ++tries < 6) { GoTo(village.Seat(this, out var seat) ? seat : village.at); return; }
                Game.strangers.Back(this);
                wear.Carry(null);
                if (trip == Trip.Feast) wear.Show(job);
                load = 0;
                trip = Trip.None;
                returning = false;
                state = State.Working;
                restUntil = clock + 1f;
                return;
            }
            if (Flat(Position, home.StoreAt) > home.StoreReach + Radius + 1f && ++tries < 5) { GoTo(home.StoreSpot(this)); return; }
            Face(home.StoreAt, dt);
            Swing(dt);
            workClock += dt;
            if (workClock < GrabTime) return;
            body.armReach = 0f;
            if (tries < 5)
            {
                if (trip == Trip.Pay) { Game.strangers.Paid(this); wear.Carry(null); load = 0; }
                else Game.strangers.Grab(this);
            }
            Travel(true);
        }

        /// It belongs to another village from now on.
        public void MoveTo(Village v)
        {
            village.members.Remove(this);
            Leave();
            Stop();
            if (chief)
            {
                strong = true;
                chief = false;
                if (headdress != null) CellAssets.Kill(headdress.gameObject);
                headdress = null;
            }
            trip = Trip.None;
            returning = false;
            load = 0;
            wear.Carry(null);
            village = v;
            v.members.Add(this);
            transform.SetParent(v.transform, true);
            job = Job.None;
            gameObject.name = "member";
            wear.Show(Job.None);
            if (v.Dressed) Dress();
            if (v.Knows(Idea.FacePaint)) wear.Paint();
            Well();
            state = State.Ordered;
            restUntil = float.MaxValue;
            if (v.Seat(this, out var seat)) GoTo(seat);
        }
    }
}

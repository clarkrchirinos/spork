using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// A member at a feast: a guest on its way there and at the fire, and one of yours that sits down with them.
    public partial class Member
    {
        /// It is a guest, and hasn't gone home yet.
        public bool Guest => trip == Trip.Feast && !returning && state != State.Dead;
        /// How close to its place counts as there.
        const float AtSeat = 1.6f;

        /// Off to the feast. wait: they go one behind the other.
        public void ToFeast(float wait)
        {
            Leave();
            foe = null;
            trip = Trip.Feast;
            returning = false;
            state = State.Away;
            tries = 0;
            hold = wait;
            // (Tools stay at home. Most of the time.)
            wear.Show(Game.strangers.HidesSpear(this) ? Job.Hunter : Job.None);
            GoTo(Game.strangers.GuestSeat(this));
        }

        public void LeaveFeast()
        {
            if (trip != Trip.Feast) return;
            foe = null;
            body.armReach = 0f;
            wear.Show(job);
            if (state != State.Dead && !Beaten) Travel(true);
        }

        /// It stops for a moment and puts its head together with this one.
        public void Whisper(Member with, float secs)
        {
            hold = secs;
            whisper = with;
        }
        Member whisper;

        /// It takes its place, or goes there. True if it is there.
        bool Sit(Vector3 seat)
        {
            if (Walking) return false;
            if (Flat(Position, seat) < AtSeat) return true;
            if (clock >= nextLook)
            {
                nextLook = clock + 1.5f;
                GoTo(seat);
            }
            return false;
        }

        void Feast(Vector3 seat, bool eats, Vector3 look, float dt)
        {
            bool there = Sit(seat);
            if (there) Face(look, dt);
            if (there && eats) Swing(dt);
            else body.armReach = 0f;
        }

        void StepGuest(float dt)
        {
            var all = Game.strangers;
            if (all.Trap)
            {
                // Out with it: they go for whoever is nearest.
                if (clock < nextFoe) return;
                nextFoe = clock + FoeLook;
                if (CanFight && Game.fights.NextFoe(this) is Member other) Fight(other);
                return;
            }
            if (hold > 0f)
            {
                if (whisper != null) Face(whisper.Position, dt);
                return;
            }
            whisper = null;
            if (all.Stares(this)) { Feast(all.StareSpot(this), false, Game.home.StoreAt, dt); return; }
            Feast(all.GuestSeat(this), all.Eats(this), all.FeastAt, dt);
        }

        /// One of yours, while there is a feast.
        void StepHost(float dt)
        {
            var all = Game.strangers;
            Feast(all.HostSeat(this), all.EatingTime, all.FeastAt, dt);
        }

        /// The guests are here: whatever it was doing can wait.
        public void CallToFeast()
        {
            if (!Fit || job == Job.Guard || lost) return;
            if (state != State.Working && !chief) return;
            Leave();
            Stop();
            restUntil = 0f;
            nextLook = 0f;
        }
    }
}

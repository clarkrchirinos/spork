using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// A member that is a wild creature or one of your pack; and visits to a village of friends.
    public partial class Member
    {
        /// It lives at a nest, or it is one of the giants. (Your pack isn't wild any more.)
        public bool Wild => village.wild != null;
        public bool Giant => Wild && village.wild.kind == CreatureKind.Giant;
        /// One of your pack.
        public bool Ally => village.guests != null && village == village.guests.pack;

        // ---------- Being hunted ----------

        /// Shy ones run from a hunter this near, for a moment; then they have to catch their breath.
        public const float ShyNotice = 8f, FleeTime = 2.2f, TiredFor = 14f, FleePace = 1.5f;
        /// A calm one's kick never takes a hunter below this.
        const float KickLeaves = 0.25f;
        float fleeing, rested;

        void Notice(Member hunter, float gap)
        {
            if (!Wild || village.wild.kind != CreatureKind.Shy || gap > ShyNotice || hold > 0f || clock < rested) return;
            rested = clock + TiredFor;
            var away = (Position - hunter.Position).normalized;
            if (!finder.Snap(Position + away * 9f, 5f, out var to)) return;
            fleeing = FleeTime;
            GoTo(to);
        }

        void HitBack(Member hunter)
        {
            if (!Wild || village.wild.kind != CreatureKind.Calm || hunter.health <= KickLeaves) return;
            body.MouthVisual?.Act(clock);
            var d = hunter.Position - Position;
            d.y = 0f;
            hunter.TakeHit(Mathf.Min(Hit * Spork.Menu.GameSettings.Hurts, (hunter.health - KickLeaves) * hunter.MaxHealth), null, d.normalized * 1.5f);
        }

        // ---------- The giant ----------

        /// It stops where it is.
        public void Stand() => Stop();

        /// Up and down on the same spot, with its face to what it wants to break.
        public void Stamp(Vector3 at, float dt)
        {
            state = State.Ordered;
            restUntil = float.MaxValue;
            Face(at, dt);
            Swing(dt);
        }

        // ---------- Visits ----------

        public const float VisitTime = 14f;
        Village visiting;

        /// Off to a village of friends, to look at their fire for a while.
        public void Visit(Village to)
        {
            Leave();
            Stop();
            visiting = to;
            trip = Trip.Visit;
            Travel(false);
        }

        Vector3 VisitSpot()
        {
            var d = Position - visiting.at;
            d.y = 0f;
            return finder.Snap(visiting.at + Quaternion.Euler(0f, seed % 60 - 30f, 0f) * d.normalized * 6.5f, 5f, out var spot) ? spot : visiting.at;
        }

        void StepVisit(float dt)
        {
            if (Walking) return;
            if (returning)
            {
                if (Flat(Position, village.at) > 16f && ++tries < 6) { GoTo(village.Seat(this, out var seat) ? seat : village.at); return; }
                trip = Trip.None;
                returning = false;
                state = State.Working;
                restUntil = clock + 1f;
                return;
            }
            if (Flat(Position, visiting.at) > 13f && ++tries < 5) { GoTo(VisitSpot()); return; }
            Face(visiting.at, dt);
            if ((workClock += dt) > VisitTime) Travel(true);
        }
    }
}

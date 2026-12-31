using System.Collections.Generic;
using UnityEngine;

namespace Spork.CreatureStage
{
    /// The player's pack: up to 3 friends that follow the player around and help in fights. A friend joins with E next to
    /// it and goes home with E again; a pack friend that gets beaten falls over, leaves the pack and later goes home to
    /// its nest (still a friend, and it can be invited again).
    public partial class Wildlife
    {
        public readonly List<WildCreature> pack = new List<WildCreature>();
        /// What the pack attacks: the creature the player is fighting, or the one biting the player.
        public WildCreature packTarget;

        public const int MaxPack = 3;
        /// A pack friend jumps to the player if it's left this far behind, and gives up on a target this far from the player.
        public const float PackCatchUp = 40f, PackLeash = 25f;
        /// How hard a pack friend's bite is, compared to its attack parts, and how fast it heals while following.
        public const float PackHitShare = 0.8f, PackHeal = 0.02f;

        public bool PackFull => pack.Count >= MaxPack;

        /// Asks a friend to join the pack. Only friends, and only while there's room.
        public bool Invite(WildCreature w)
        {
            if (w == null || !w.friend || w.inPack || !w.Awake || PackFull) return false;
            w.inPack = true;
            w.state = WildCreature.State.Wander;
            pack.Add(w);
            return true;
        }

        /// Sends a pack friend back to its nest.
        public void SendHome(WildCreature w)
        {
            if (w == null || !w.inPack) return;
            w.inPack = false;
            pack.Remove(w);
            if (packTarget == null || !packTarget.Awake) packTarget = null;
            w.goal = w.home;
            w.nextGoal = w.clock + 20f;
            w.state = WildCreature.State.Wander;
        }

        /// Where a pack friend walks: a spread-out line behind the player.
        Vector3 Slot(WildCreature w, LandPlayer player)
        {
            int i = Mathf.Max(0, pack.IndexOf(w));
            float angle = i == 0 ? 150f : i == 1 ? -150f : 180f;
            float back = player.Radius + w.Radius + 1.5f + i * 0.8f;
            var dir = Quaternion.Euler(0f, angle, 0f) * Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
            var at = player.transform.position + dir * back;
            at.y = Island.Height(at.x, at.z);
            return at;
        }

        void StepPack(WildCreature w, float dt, LandPlayer player)
        {
            w.clock += dt;
            w.health = Mathf.Min(w.maxHealth, w.health + PackHeal * w.maxHealth * dt);
            var p = player.transform.position;
            if (packTarget != null && (!packTarget.Awake || packTarget.friend || (packTarget.Position - p).magnitude > PackLeash)) packTarget = null;

            Vector3 wish = Vector3.zero;
            float speed = w.Speed * 0.6f;
            if (packTarget != null)
            {
                // Helping: go for the target and bite it.
                var tv = packTarget.Position - w.Position; tv.y = 0f;
                float dv = tv.magnitude, reach = w.Radius + packTarget.Radius + AttackReach * w.size;
                if (dv > reach * 0.85f) wish = tv / Mathf.Max(0.01f, dv);
                speed = w.Speed * 1.3f;
                if (dv < reach)
                {
                    if (dv > 0.01f) w.transform.rotation = Quaternion.RotateTowards(w.transform.rotation, Quaternion.LookRotation(tv / dv), 400f * dt);
                    if (w.clock >= w.nextAttack)
                    {
                        w.nextAttack = w.clock + AttackGap;
                        w.body.MouthVisual?.Act(w.clock);
                        Hit(packTarget, Mathf.Max(0.3f, w.stats.Attack) * PackHitShare);
                    }
                }
            }
            else
            {
                // Following: left far behind (or across water), it catches up at once.
                var slot = Slot(w, player);
                var ts = slot - w.Position; ts.y = 0f;
                if ((p - w.Position).magnitude > PackCatchUp)
                {
                    w.transform.position = slot;
                    w.velocity = Vector3.zero;
                    ts = Vector3.zero;
                }
                float ds = ts.magnitude;
                if (ds > 0.6f) wish = ts / ds;
                speed = ds > 4f ? Mathf.Max(w.Speed * 1.5f, player.MaxSpeed * 1.7f) : Mathf.Lerp(w.Speed * 0.3f, player.MaxSpeed * 1.2f, ds / 4f);
            }
            MoveBy(w, wish, speed, dt);
        }

        /// A pack friend nearer to the chasing creature than the player is (it gets bitten first), or null.
        WildCreature CloserPackFriend(WildCreature chaser, float playerDist)
        {
            WildCreature best = null;
            float bestD = playerDist;
            foreach (var m in pack)
            {
                if (!m.Awake) continue;
                float d = new Vector3(m.Position.x - chaser.Position.x, 0f, m.Position.z - chaser.Position.z).magnitude;
                if (d < bestD) { bestD = d; best = m; }
            }
            return best;
        }

        /// A wild creature bites a pack friend. At zero health it's beaten: it falls over, leaves the pack and goes
        /// home later. It stays a friend.
        public void HurtPackFriend(WildCreature m, WildCreature by)
        {
            float dmg = (by.Giant ? GiantDamage : by.Damage) * m.maxHealth * 1.5f * Spork.Menu.GameSettings.Hurts;
            m.health = Mathf.Max(0f, m.health - dmg);
            if (packTarget == null) packTarget = by;
            if (m.health > 0f) return;
            pack.Remove(m);
            m.inPack = false;
            m.state = WildCreature.State.Beaten;
            m.until = m.clock + GetUpAfter;
            m.velocity = Vector3.zero;
            m.transform.rotation = Quaternion.LookRotation(m.transform.forward) * Quaternion.Euler(0f, 0f, 80f);
            m.transform.position += Vector3.up * m.Radius * 0.4f;
            m.body.walk = 0f;
            game.PackFriendBeaten(m);
        }

        /// The player was beaten and woke at the nest: the pack comes along.
        public void PackToPlayer(LandPlayer player)
        {
            packTarget = null;
            foreach (var m in pack)
            {
                m.transform.position = Slot(m, player);
                m.velocity = Vector3.zero;
            }
        }
    }
}

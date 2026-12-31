using System.Collections.Generic;
using System.Linq;
using Spork.CreatureStage;
using Spork.UI;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// Fights that are not about you: others attack others. As long as nothing of yours is near they are only reckoned (CivMind.cs), and
    /// smoke stands over the city. Come to help, and the attackers are really there. Also friends who help you, and boats that lost their way.
    public partial class Civs
    {
        public class Siege { public Minds.Plan plan; public Town town; public readonly List<Vehicle> who = new List<Vehicle>(); public float clock; }
        public readonly List<Siege> sieges = new List<Siege>();
        /// Those who go home, and are gone when they are there.
        readonly List<Vehicle> strays = new List<Vehicle>();
        /// How near you have to come to help, and how long they fight then at most.
        const float HelpNear = 120f, Longest = 260f;
        const int HelpShells = 2000;

        void Arrived(Minds.Plan p)
        {
            if (p.aim != Minds.Aim.Raid && p.aim != Minds.Aim.Take) return;
            var t = TownAt(p.to);
            Civ who = Of(p.civ), whose = Of(t.Owner);
            // (Said only if it is about somebody you know, or near.)
            if (!whose.war && (whose.Mood >= Civ.Friendly || Seen(t.At)) || who.Mood >= Civ.Fond)
                game.hud.events.Add($"The {who.Name} attack <b>{t.Name}</b>, a city of the {whose.Name}." + (whose.war ? "" : $" If your vehicles help there, the {whose.Name} won't forget it."), 18f, false, t.At);
        }

        void Sieges(float dt)
        {
            foreach (var v in strays.ToList()) if (v.body == null || v.strength <= 0f) strays.Remove(v); else if (!v.Moving && v.aboard == null) { strays.Remove(v); Vanish(v); }
            foreach (var p in minds.plans.ToList())
            {
                if (p.stage != 1 || p.real || p.aim != Minds.Aim.Raid && p.aim != Minds.Aim.Take) continue;
                var t = TownAt(p.to);
                Smoke(t, dt);
                if (t.Owner > 0 && !War(t.Owner) && !Towns.Fighting(t) && Fleet.yours.Exists(v => v.Stands && !v.n.Kind && Far(v.at, t.At) < HelpNear)) Really(p, t);
            }
            foreach (var s in sieges.ToList()) Fight(s, dt);
            Helpers(dt);
        }

        void Vanish(Vehicle v)
        {
            if (v.Land) game.look.puffs.Burst(v.at, 0.6f, 8, 1.2f, 0.9f, 0.6f, LandLook.Dust(v.at, 0.4f));
            Fleet.Remove(v);
        }

        void Smoke(Town t, float dt)
        {
            var puffs = game.look.puffs;
            if ((t.At - game.cam.transform.position).sqrMagnitude > 600f * 600f || puffs.R(0f, 1f) > dt * 4f) return;
            var at = t.At + Quaternion.Euler(0f, puffs.R(0f, 360f), 0f) * Vector3.forward * puffs.R(12f, 34f);
            at.y = game.world.Height(at.x, at.z) + 2f;
            puffs.Add(at, Vector3.up * puffs.R(1.6f, 2.8f) + LandLook.Wind, puffs.R(3f, 5f), 0.8f, puffs.R(2.4f, 4f), new Color(0.3f, 0.26f, 0.3f, 0.4f));
        }

        /// You are there: now it is fought out.
        void Really(Minds.Plan p, Town t)
        {
            var beach = t.Beach;
            if (beach == null) return;
            var c = Of(p.civ);
            var s = new Siege { plan = p, town = t };
            var land = Fleet.ways.On(t.isle);
            int many = Mathf.Clamp(Mathf.RoundToInt(p.force * 0.7f) + 1, 2, 5);
            var way = Vector3.ProjectOnPlane(t.At - beach.land, Vector3.up).normalized;
            // (They have got as far as the outermost houses already.)
            var from = land.Snap(t.At - way * Mathf.Min(52f, Far(t.At, beach.land)), 0, beach.land);
            for (int i = 0; i < many; i++)
            {
                bool flies = c.character == Character.Flying && i % 3 == 1;
                var d = flies ? Design.SurpriseAir(dice, x => x.start || minds.clock > 2400f, c.colour, true) : Design.Surprise(dice, x => x.start || minds.clock > 2400f, c.colour, true);
                var at = land.Snap(from + Quaternion.Euler(0f, i * 137.5f, 0f) * Vector3.forward * 4f * Mathf.Sqrt(i), d.Numbers().Grade, from);
                s.who.Add(Fleet.Add(d, at, Quaternion.LookRotation(way).eulerAngles.y, c.id));
            }
            p.real = true;
            sieges.Add(s);
            foreach (var f in Fleet.forts) if (f.town == t) f.helps = true;
            Calm();
            game.hud.events.Add($"The {c.Name} are before <b>{t.Name}</b>! Its towers fight on your side.", 10f, true, t.At);
        }

        void Fight(Siege s, float dt)
        {
            s.clock += dt;
            Smoke(s.town, dt);
            s.who.RemoveAll(v => v.strength <= 0f || v.order == Vehicle.Order.Leave && Stray(v));
            var c = Of(s.plan.civ);
            if (s.who.Count == 0)
            {
                Part(s);
                minds.Drive(s.plan);
                if (s.town.Owner < 1) return;
                var them = Of(s.town.Owner);
                float before = them.Mood;
                Did(Deed.Help, them.id);
                c.Remember(Deed.WithRivals, 3f);
                game.Shells += HelpShells;
                game.sounds.War("Cheer", s.town.At, 0.6f, 1f);
                game.hud.events.Add($"<b>{s.town.Name}</b> is saved! The {them.Name} thank you, with {HelpShells} shells.", 16f, false, s.town.At);
                Mood(them, before);
                return;
            }
            bool near = Fleet.yours.Exists(v => v.Alive && Far(v.at, s.town.At) < HelpNear * 1.8f);
            if (s.clock > Longest || !near && s.clock > 20f || s.town.Owner < 1)
            {
                // (You are gone again: the dice go on where they were.)
                foreach (var v in s.who) Leave(v);
                Part(s);
                (s.plan.real, s.plan.age) = (false, s.plan.stay);
                return;
            }
            foreach (var v in s.who)
            {
                if (v.order == Vehicle.Order.Attack && v.target != null) { if (v.target is Fort && Fleet.yours.Find(o => o.Stands && o.Land && o.Far(v.at) < 12f) is Vehicle o_) v.Send(Vehicle.Order.Attack, o_.at, o_); continue; }
                Target best = s.town.towers.Where(f => f.Stands).OrderBy(f => f.Far(v.at)).FirstOrDefault();
                best ??= Fleet.yours.Where(o => o.Stands && o.Land && Far(o.at, s.town.At) < HelpNear).OrderBy(o => o.Far(v.at)).FirstOrDefault();
                if (best != null) v.Send(Vehicle.Order.Attack, best.At, best);
                else if (!v.Moving && Far(v.at, s.town.At) > 26f) v.Send(Vehicle.Order.Go, Fleet.ways.On(s.town.isle).Snap(s.town.At + Vector3.ProjectOnPlane(v.at - s.town.At, Vector3.up).normalized * 16f, v.n.Grade, v.at));
            }
        }

        bool Stray(Vehicle v) { if (!strays.Contains(v)) strays.Add(v); return true; }
        void Leave(Vehicle v) { if (!v.Alive) return; game.raids.SendHome(v); Stray(v); }

        void Part(Siege s)
        {
            sieges.Remove(s);
            foreach (var f in Fleet.forts) if (f.town == s.town) f.helps = false;
            Calm();
        }

        /// Is this one of the fights of others?
        public bool Besieges(Vehicle v) => v.helps || strays.Contains(v) || sieges.Exists(s => s.who.Contains(v));
        public bool Besieged(Town t) => sieges.Exists(s => s.town == t);

        // ---------- Friends who come to help ----------

        readonly List<Vehicle> helpers = new List<Vehicle>();
        Vehicle helpBoat;
        float helpIn = -1f;
        int helpBy;
        SeaWays.Beach helpTo;
        public int Helping => helpers.Count;

        /// A raid is on its way to a city of yours: whoever is fond of you comes, too.
        public void Raided(int by, SeaWays.Beach at)
        {
            var friend = all.Where(c => c.id != by && !c.war && c.Mood >= Civ.Fond && Cities(c.id) > 0).OrderByDescending(c => c.Mood).FirstOrDefault();
            if (friend == null || helpers.Count > 0) return;
            (helpBy, helpTo, helpIn) = (friend.id, at, 14f);
            friend.Remember(Deed.WithRivals, 0f);
        }

        void Helpers(float dt)
        {
            if (helpIn > 0f && (helpIn -= dt) <= 0f && game.raids.Going)
            {
                var c = Of(helpBy);
                var out_ = Vector3.ProjectOnPlane(helpTo.water - helpTo.land, Vector3.up).normalized;
                var from = Fleet.ways.Afloat(helpTo.water + out_ * 130f + Vector3.Cross(Vector3.up, out_) * 60f);
                helpBoat = Fleet.Add(Design.SurpriseBoat(dice, p => p.start, c.colour, true, true), from, Quaternion.LookRotation(-out_).eulerAngles.y, c.id);
                helpBoat.helps = true;
                var water = Fleet.ways.Afloat(helpTo.water + Vector3.Cross(Vector3.up, out_) * 26f);
                var to = new SeaWays.Beach { isle = helpTo.isle, land = helpTo.land, water = water };
                var trip = new Fleet.Trip { boat = helpBoat, from = to, to = to, stage = Fleet.Stage.Sailing, rest = from };
                for (int i = 0; i < 2; i++)
                {
                    var v = Fleet.Add(Design.Surprise(dice, p => true, c.colour, true), helpTo.land, 0f, c.id);
                    v.helps = true;
                    Fleet.Board(v, helpBoat);
                    v.hop = 1f;
                    v.cross = new Crossing { from = to, to = to, goal = to.land };
                    trip.who.Add(v);
                    helpers.Add(v);
                }
                helpBoat.Send(Vehicle.Order.Go, water);
                Fleet.trips.Add(trip);
                game.hud.events.Add($"The {c.Name} send you a boat with two vehicles, to help!", 14f, false, helpTo.land);
            }
            helpers.RemoveAll(v => v.strength <= 0f || v.order == Vehicle.Order.Leave && Stray(v));
            if (helpBoat != null && helpBoat.strength <= 0f) helpBoat = null;
            if (helpers.Count == 0 && helpBoat == null) return;
            bool over = !game.raids.Going || game.raids.Leaving;
            if (over)
            {
                if (helpBoat != null && !Fleet.trips.Exists(t => t.boat == helpBoat)) { foreach (var v in helpers.ToList()) if (v.aboard == helpBoat) helpers.Remove(v); Leave(helpBoat); helpBoat = null; }
                foreach (var v in helpers.ToList()) if (v.aboard == null) { Leave(v); helpers.Remove(v); }
                return;
            }
            foreach (var v in helpers)
            {
                if (v.aboard != null || v.order == Vehicle.Order.Attack && v.target != null || v.Moving && v.hop < 1f) continue;
                var foe = game.raids.raiders.Where(o => o.Stands).OrderBy(o => o.Far(v.at)).FirstOrDefault();
                if (foe != null) v.Send(Vehicle.Order.Attack, foe.at, foe);
            }
        }

        readonly Dictionary<Town, float> rallied = new Dictionary<Town, float>();

        /// You attack a city: a friend of its people sends somebody, too.
        public void Rally(Town t)
        {
            if (rallied.TryGetValue(t, out float when) && clock - when < 900f) return;
            rallied[t] = clock;
            var friend = all.Where(c => c.id != t.Owner && c.Likes(t.Owner) && c.Mood < Civ.Fond && c.force > 1.5f && Cities(c.id) > 0).OrderByDescending(c => c.force).FirstOrDefault();
            if (friend == null) return;
            friend.force -= 1.2f;
            friend.Remember(Deed.Friends);
            var land = Fleet.ways.On(t.isle);
            for (int i = 0; i < 2; i++)
            {
                var way = Quaternion.Euler(0f, 60f + i * 180f, 0f) * Vector3.forward;
                var d = Design.Surprise(dice, p => p.start || t.rank > 4, friend.colour, true);
                var v = Fleet.Add(d, land.Snap(t.At + way * 13f, 0), 60f + i * 180f, friend.id);
                (v.guard, v.post) = (true, land.Snap(t.At + way * 27f, v.n.Grade, v.at));
                v.Send(Vehicle.Order.Go, v.post);
                t.guards.Add(v);
            }
            game.hud.events.Add($"The {friend.Name} are friends of the {Of(t.Owner).Name}, and help to defend {t.Name}.", 12f, true, t.At);
        }

        // ---------- A boat that has lost its way ----------

        public Vehicle lost { get; private set; }
        float lostIn = 560f, lostFor;

        void Lost(float dt)
        {
            if (lost != null)
            {
                if (lost.body == null || lost.strength <= 0f) { lost = null; return; }
                if (lost.order == Vehicle.Order.Leave) { if (!lost.Moving || !Seen(lost.at) && (lostFor += dt) > 20f) { Fleet.Remove(lost); lost = null; } return; }
                var c = Of(lost.side);
                var guide = Fleet.yours.Find(v => v.Boat && v.Alive && Far(v.at, lost.at) < 20f);
                lostFor += dt;
                if (guide == null && lostFor < 420f && Cities(c.id) > 0) return;
                if (guide != null)
                {
                    float before = c.Mood;
                    Did(Deed.LostBoat, c.id);
                    lost.strength = lost.most;
                    Fleet.Glad(lost);
                    game.sounds.War("Cheer", lost.at, 0.45f, 1f);
                    game.hud.events.Add($"You show the boat of the {c.Name} the way home. They will tell everybody about it!", 14f);
                    Mood(c, before);
                }
                lostFor = 0f;
                var home = Towns.NearestOf(c.id, lost.at);
                lost.Send(Vehicle.Order.Leave, home != null ? home.Water : Fleet.ways.Afloat(lost.at * 1.5f));
                return;
            }
            if ((lostIn -= dt) > 0f) return;
            lostIn = R(620f, 1000f);
            LoseBoat();
        }

        /// Somebody's boat drifts about near your city. (Also for the checks.)
        public bool LoseBoat()
        {
            if (lost != null || !Fleet.yours.Exists(v => v.Boat) || !Towns.Held.Any()) return false;
            var who = all.FindAll(c => !c.war && c.Mood > Civ.Angry && c.Mood < Civ.Delighted && Cities(c.id) > 0);
            if (who.Count == 0) return false;
            var c = who[dice.Next(who.Count)];
            var haven = Fleet.Haven;
            float turn = R(0f, 360f);
            Vector3? at = null;
            for (int i = 0; i < 16 && at == null; i++)
            {
                var p = Fleet.ways.Afloat(haven + Quaternion.Euler(0f, turn + i * 137.5f, 0f) * Vector3.forward * R(110f, 170f));
                if (Far(p, haven) > 80f && Fleet.ways.Sea.Joined(p, haven, 0)) at = p;
            }
            if (at == null) return false;
            lost = Fleet.Add(Design.SurpriseBoat(dice, p => p.start, c.colour), at.Value, turn, c.id);
            lost.calm = true;
            lost.strength = lost.most * 0.4f;
            lostFor = 0f;
            game.hud.events.Add($"A boat of the {c.Name} has <b>lost its way</b> near your city. Send one of your boats beside it, to show it the way home.", 24f, false, at.Value);
            return true;
        }
    }
}

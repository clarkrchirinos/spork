using System.Collections.Generic;
using System.Linq;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.UI;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// The twelve in the real world: what they decide (CivMind.cs) is done here, and what you do they remember. War and peace, buying a
    /// city, joining. (What vehicles do for it is in Errands.cs, the fights of the others in Sieges.cs, their boats in Travellers.cs.)
    public partial class Civs
    {
        readonly ModernWarGame game;
        ModernSave M => game.data.modern;
        Fleet Fleet => game.fleet;
        Towns Towns => game.towns;
        readonly System.Random dice;
        float R(float a, float b) => a + (b - a) * (float)dice.NextDouble();
        public readonly List<Civ> all;
        public Minds minds { get; private set; }
        public Travellers travellers { get; private set; }
        public Pennants pennants { get; private set; }
        float clock, nextLook;

        /// How long after a peace they surely leave you alone.
        public const float Truce = 600f;

        public Civs(ModernWarGame g)
        {
            game = g;
            dice = new System.Random(g.data.map * 41 + M.days * 7 + 11);
            if (M.civs.Count == CivLibrary.PerGame) { all = M.civs.Select((s, i) => Civ.Of(s, i + 1)).ToList(); return; }
            all = PretendWorld.Deal(g.data.map);
            // What they have heard of you.
            int peaces = States(1), beaten = States(2);
            foreach (var c in all) { if (peaces > 0) c.Remember(Deed.Peaceful, peaces); if (beaten > 0) c.Remember(Deed.Warlike, beaten); }
            Of(Lookout).war = true;
        }

        /// How many towns of the first war ended like this (1: peace, 2: beaten).
        int States(int state)
        {
            var w = game.data.war;
            if (w == null || w.version == 0 || w.isles.Count < 3) return 0;
            int n = 0;
            for (int i = 0; i < 4; i++) if (w.TownOf(i)?.state == state) n++;
            return n;
        }

        /// Who has the lookout on your island: one of those that love a fight.
        public int Lookout { get { var fierce = all.FindAll(c => c.character == Character.Fierce); return fierce[Mathf.Abs(game.data.map) % fierce.Count].id; } }

        public Civ Of(int id) => id >= 1 && id <= all.Count ? all[id - 1] : null;
        public bool War(int id) => Of(id)?.war ?? false;
        /// Would they come to take something from you?
        public bool Hostile(int id) { var c = Of(id); return c != null && (c.war || c.truce <= 0f && c.Mood <= Civ.Angry); }
        public int Cities(int id) => Towns.all.Count(t => t.Owner == id);
        /// What you begin with because of the first war: a land vehicle, a trading boat.
        public (bool vehicle, bool boat) Gifts => (States(2) == 4, States(1) >= 2);

        /// After the cities stand.
        public void Settle()
        {
            var spots = game.pretend.cities.ConvertAll(c => new Minds.Spot { at = c.at, isle = c.isle, owner = c.empty ? -1 : c.owner, size = c.size, closed = c.isle == 0 });
            foreach (var t in Towns.all) Bind(t, spots[t.place.index]);
            minds = new Minds(all, spots, game.data.map * 7 + M.days) { clock = M.clock, founded = Founded, taken = Changed, arrived = Arrived, driven = p => Towns.Harm(TownAt(p.to), 0.3f) };
            travellers = Travellers.Make(game);
            game.pretend.seen = Seen;
            pennants = Pennants.Make(game);
            foreach (var v in Fleet.yours) if (v.route > 0 && Towns.all.Find(t => t.place.index == v.route - 1) is Town to && to.Owner > 0) Trade(v, to, false);
            Calm();
        }

        static void Bind(Town t, Minds.Spot s) { t.spot = s; s.walls = 0.8f + 0.05f * t.rank; }
        Town TownAt(Minds.Spot s) => Towns.all.Find(t => t.spot == s);

        public void ToSave()
        {
            M.clock = minds.clock;
            // (Those who are on their way are home again.)
            M.civs = all.ConvertAll(c => { var s = c.ToSave(); s.force += minds.plans.Where(p => p.civ == c.id).Sum(p => p.force); return s; });
            M.places = game.pretend.ToSave();
        }

        // ---------- What you can see ----------

        readonly List<(Vector3 at, float far)> eyes = new List<(Vector3, float)>();
        /// Is something of yours near enough to see it?
        public bool Seen(Vector3 p)
        {
            foreach (var (at, far) in eyes) { float x = at.x - p.x, z = at.z - p.z; if (x * x + z * z < far * far) return true; }
            return false;
        }

        void Look()
        {
            eyes.Clear();
            foreach (var t in Towns.Held) eyes.Add((t.At, 210f));
            foreach (var v in Fleet.yours) if (v.aboard == null) eyes.Add((v.at, 105f));
        }

        // ---------- What they remember ----------

        /// The food you like, too, is a better present; and those who are careful are touched most by one.
        public float Taste(Civ c)
        {
            bool same = CreatureStats.From(c.creature.design).diet == CreatureStats.From(game.data.creature).diet;
            return (same ? 1.2f : 0.9f) * (c.character == Character.Careful ? 1.3f : 1f);
        }

        /// You did something to somebody.
        public void Did(Deed d, int owner, float times = 1f)
        {
            var c = Of(owner);
            if (c == null) return;
            c.Remember(d, times);
            if (d != Deed.Trade && d != Deed.Gifts && d != Deed.Songs && d != Deed.Feast && d != Deed.Help) return;
            // (Their rivals see that, too.)
            foreach (var o in all) if (o.Hates(owner)) o.Remember(Deed.WithRivals, times * (d == Deed.Help ? 2f : d == Deed.Feast ? 1f : 0.3f));
        }

        // ---------- War and peace ----------

        /// From now on you are at war with them. byYou: you began it.
        public void Declare(int id, bool byYou)
        {
            var c = Of(id);
            if (c == null || c.war) return;
            (c.war, c.truce) = (true, 0f);
            errands.RemoveAll(e => e.town != null && e.town.Owner == id);
            if (byYou)
            {
                c.Remember(Deed.War);
                foreach (var o in all) { if (o.Likes(id)) o.Remember(Deed.Friends, 0.5f); if (o.Hates(id)) o.Remember(Deed.Rivals, 0.3f); }
                game.hud.events.Add($"You are <b>at war</b> with the {c.Name} now. Their friends don't like that, their rivals do.", 16f, true);
            }
            Calm();
        }

        /// Why there can be no peace just now; null: there can.
        public string WhyNoPeace(Civ c)
        {
            int price = Winning.Peace(c, Cities(c.id));
            return game.Shells < price ? $"You need {price - Mathf.FloorToInt(game.Shells)} more shells." : null;
        }

        public bool MakePeace(Civ c)
        {
            if (!c.war || WhyNoPeace(c) != null) return false;
            game.Shells -= Winning.Peace(c, Cities(c.id));
            (c.war, c.truce) = (false, Truce);
            // (Half of it is forgotten at once.)
            foreach (var m in c.mind) if (m.deed == (int)Deed.War || m.deed == (int)Deed.Towers || m.deed == (int)Deed.Vehicles) m.much *= 0.5f;
            game.raids.Peace(c.id);
            foreach (var v in Fleet.yours) if (v.target != null && v.target.side == c.id) v.Stop();
            Calm();
            game.sounds.War("Cheer", game.cam.transform.position, 0.3f, 1f);
            game.hud.events.Add($"<b>Peace</b> with the {c.Name}. Now you can trade with them, and make friends.", 16f);
            game.autoSave.Soon();
            return true;
        }

        /// Whoever is at peace with you is not shot at, and shoots at nobody.
        void Calm()
        {
            foreach (var f in Fleet.forts) f.calm = f.side > 0 && (f.town != null || f.building != null) && !War(f.side) && !f.helps;
            foreach (var t in Towns.all) foreach (var g in t.guards) if (g.side == t.Owner) g.calm = !War(g.side);
        }

        // ---------- Cities that change hands ----------

        /// A city was won by you.
        public void Won(Town t, int was, Way way)
        {
            if (t.spot != null) (t.spot.owner, t.spot.since) = (0, 0f);
            errands.RemoveAll(e => e.town == t);
            var c = Of(was);
            if (c == null) return;
            if (way == Way.Force)
            {
                Did(Deed.City, was);
                foreach (var o in all) { if (o.Likes(was)) o.Remember(Deed.Friends); if (o.Hates(was)) o.Remember(Deed.Rivals); }
            }
            Calm();
            if (Cities(was) == 0) Out(c);
        }

        /// One of yours was lost to them.
        public void LostTo(Town t, int side)
        {
            if (t.spot != null) (t.spot.owner, t.spot.since) = (side, 0f);
            Calm();
        }

        void Out(Civ c)
        {
            c.war = false;
            minds.plans.RemoveAll(p => p.civ == c.id && !p.real);
            game.hud.events.Add($"The {c.Name} have no city of their own any more. Their people live on where they are.", 14f);
        }

        public string WhyNotSold(Town t) => Winning.WhyNotSold(t, Of(t.Owner), Cities(t.Owner), game.Shells);
        public bool Buy(Town t)
        {
            var c = Of(t.Owner);
            if (c == null || WhyNotSold(t) != null) return false;
            int price = Winning.Price(t, c);
            game.Shells -= price;
            c.shells += price;
            Towns.Take(t, 0, Way.Trade);
            return true;
        }

        public bool WouldJoin(Civ c) => !c.war && c.Mood >= Civ.Delighted && Cities(c.id) > 0;
        /// All their cities are yours, too, and there is a feast.
        public bool Join(Civ c)
        {
            if (!WouldJoin(c)) return false;
            var theirs = Towns.all.Where(t => t.Owner == c.id).ToList();
            foreach (var t in theirs) Towns.Take(t, 0, Way.Friendship);
            Feast.Hold(game, theirs[0], c.creature.design);
            return true;
        }

        // ---------- What they do by themselves ----------

        void Founded(Minds.Spot s, int id)
        {
            var place = game.pretend.cities[minds.spots.IndexOf(s)];
            game.pretend.Found(place, id, false, s.size);
            Bind(Towns.Add(place), s);
            pennants.Lay();
            game.hud.events.Add($"The {Of(id).Name} have founded a new city: <b>{place.called}</b>.", 8f, false, place.at);
            Calm();
        }

        void Changed(Minds.Spot s, int to, int from, bool force)
        {
            var t = TownAt(s);
            errands.RemoveAll(e => e.town == t);
            Towns.Passes(t, to);
            if (force) Towns.Harm(t, 0.4f);
            game.hud.events.Add($"The {Of(to).Name} have {(force ? "taken" : "won over")} <b>{t.Name}</b>, a city of the {Of(from).Name}.", 8f, false, t.At);
            Calm();
            if (Cities(from) == 0) Out(Of(from));
        }

        // ---------- Every moment ----------

        public void Step(float dt)
        {
            if (dt <= 0f || minds == null) return;
            clock += dt;
            foreach (var t in Towns.all) if (t.spot != null) t.spot.busy = Towns.Fighting(t) || sieges.Exists(s => s.town == t);
            minds.Step(dt);
            if ((nextLook -= dt) <= 0f)
            {
                nextLook = 0.5f;
                Look();
                Calm();
                foreach (var t in Towns.all)
                {
                    if (t.spot == null || t.place.real || t.place.size >= t.spot.size) continue;
                    t.place.size = t.spot.size;
                    if (game.pretend.Grown(t.place)) Towns.Repave(t.isle);
                }
                foreach (var c in all) Asks(c);
            }
            Errands(dt);
            Sieges(dt);
            Lost(dt);
            travellers.Step(dt);
            pennants.Step(dt);
        }

        /// They tell you once when something can be had.
        void Asks(Civ c)
        {
            bool now = WouldJoin(c);
            if (now && !c.asked) game.hud.events.Add($"The {c.Name} are <b>delighted</b> with you, and want to join you! Click on one of their cities.", 30f, false, Towns.NearestOf(c.id, game.Home).At);
            c.asked = now;
        }

        public void Clear() { travellers?.Clear(); pennants?.Clear(); }
    }
}

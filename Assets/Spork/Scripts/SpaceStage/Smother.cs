using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// One world that the Smother holds.
    [System.Serializable]
    public class Hold
    {
        public int key;
        /// How long it has grown there (seconds, see Smother.After).
        public float grown;
        /// Those who live there have let it in: now they are smombies.
        public bool worship;
        /// So many of its roots are burnt. (They grow again, slowly.)
        public float burnt;
        /// It hangs on the heart, by however many strands.
        [System.NonSerialized] public bool linked;
        public int Size { get { int s = 1; while (s < Smother.Sizes && grown >= Smother.After[s]) s++; return s; } }
    }
    /// A great strand from one world to another.
    [System.Serializable]
    public class Strand
    {
        public int a, b;
        public bool Has(int key) => a == key || b == key;
        public int Other(int key) => a == key ? b : a;
    }
    /// One of the two small worlds that guard its heart (kind: see Smother.GuardName).
    [System.Serializable]
    public class Guard { public int key, kind; public bool beaten; }
    /// What is saved of it.
    [System.Serializable]
    public class SmotherSave
    {
        /// The world it came from (-1: the game hasn't begun), and whether its heart is out.
        public int heart = -1;
        public bool beaten;
        public List<Hold> holds = new List<Hold>();
        public List<Strand> strands = new List<Strand>();
        public List<Guard> guards = new List<Guard>();
        /// Worlds that were freed, and how long it leaves them alone (seconds).
        public List<Peace> peace = new List<Peace>();
        [System.Serializable] public class Peace { public int key; public float left; }
        /// How long until the next world is taken, and until an ally burns a sprout.
        public float next = Smother.Every, help = Smother.HelpEvery;
        /// How many you have freed, and what you have been told: 1 that there is one, 2 that it is near.
        public int freed, told;
        /// So many it has taken since the beginning.
        public int taken;
    }

    /// The Smother: a soft black felt that begins on the far side of the stars, takes world after world, and ties them all together with great strands. To wipe
    /// it out is what the space stage is about (specs/space-stage.md, 8b).
    public class Smother
    {
        public enum Grown { None, Sprout, Patch, Thicket, Blanket, Smothered }
        public const int Sizes = 5, Most = 60, Ties = 4, HeartTies = 5, AtFirst = 2, Guards = 2, Worshippers = 3;
        /// How old it is when it gets to the next size (seconds).
        public static readonly float[] After = { 0f, 180f, 420f, 660f, 900f };
        /// How often it takes another world, how far it reaches (light years), how long a freed world has peace, how long the worlds round its heart have.
        public const float Every = 170f, Far = 22f, Peace = 900f, LongPeace = 1500f, HelpEvery = 420f;
        /// Cut off from all its strands, its heart needs so long until it can reach out again.
        public const float Stunned = 900f;
        /// What freeing a world of each size brings.
        public static readonly int[] Pays = { 0, 60, 120, 220, 350, 500 };
        public const int HeartPays = 5000, GuardPays = 1500;
        public const int ManyHeads = 1, Spider = 2;
        /// What its two guards are called.
        public const string HeadsName = "Hydravine", SpiderName = "Dreadsilk";
        public static string GuardName(int kind) => kind == ManyHeads ? HeadsName : SpiderName;

        readonly SpaceStageGame game;
        SpaceSave S => game.space;
        SmotherSave M => game.space.smother;
        System.Random dice;
        /// It has changed: whoever draws it looks again.
        public int stamp;
        float dies;

        public Smother(SpaceStageGame g) => game = g;

        public IReadOnlyList<Hold> Holds => M.holds;
        public IReadOnlyList<Strand> Strands => M.strands;
        public int Count => M.holds.Count;
        public bool Beaten => M.beaten;
        public int Heart => M.heart;
        public Star HeartStar => game.stars.all[M.heart / 8];
        public Hold Of(int key) => M.holds.Find(h => h.key == key);
        public Hold Of(PlanetPlan p) => p != null ? Of(p.Key) : null;
        public IEnumerable<Hold> At(Star s) => M.holds.Where(h => h.key / 8 == s.id);
        /// How many strands hang on that world.
        public int TiesOf(int key) { int n = 0; foreach (var s in M.strands) if (s.Has(key)) n++; return n; }
        /// Its heart can't be hurt as long as a strand feeds it.
        public bool Closed => TiesOf(M.heart) > 0;
        /// Who guards the heart on that world (0: nobody, or it is beaten); and those that are still there.
        public int GuardOf(int key) => M.guards.Find(o => !o.beaten && o.key == key)?.kind ?? 0;
        public IEnumerable<Guard> Guarding => M.guards.Where(o => !o.beaten);
        public int Allies { get { int n = 0; foreach (var b in S.bonds) if (b.sworn) n++; return n; } }
        PlanetPlan Plan(int key) => game.worlds.Plan(key);
        string Name(int key) => S.NameOf(Plan(key));
        Star StarOf(int key) => game.stars.all[key / 8];

        // ---------- How it begins ----------

        /// The game begins: everything lies as it was saved, or the Smother begins.
        public void Begin()
        {
            foreach (var s in game.stars.all) foreach (var p in s.planets) (p.felt, p.worship, p.core, p.guard) = (0, false, false, 0);
            dice = new System.Random(S.seed * 193 + 11 + M.taken * 7);
            // (What is odd in a saved game, or was never there.)
            M.holds.RemoveAll(h => h == null || !Fits(h.key) || M.holds.Find(o => o != null && o.key == h.key) != h);
            M.strands.RemoveAll(s => s == null || s.a == s.b || Of(s.a) == null || Of(s.b) == null);
            M.guards.RemoveAll(o => o == null || o.kind < 1 || o.kind > Guards || !Fits(o.key) || M.guards.Find(q => q != null && q.kind == o.kind) != o);
            if (!M.beaten) { if (M.heart < 0 || Of(M.heart) == null) First(); else Post(); }
            Dress();
            Link();
            foreach (var h in M.holds) Mark(h);
            stamp++;
        }
        /// The world of each of its giants is as that giant likes it, and stays so when it is beaten: a wasteland, black woods, plains.
        void Dress()
        {
            Lair Want(int key) => key == M.heart ? Lair.Plains : M.guards.Find(o => o.key == key) is Guard g ? g.kind == ManyHeads ? Lair.Wastes : Lair.Woods : Lair.None;
            void Put_(PlanetPlan p)
            {
                var to = Want(p.Key);
                if (p.lair == to) return;
                // (What you have changed there comes on top of it.)
                if (p.born != null) { p.born.Nest(to); p.Like(p.born); game.worlds.Apply(p); } else p.Nest(to);
                Paint(p);
            }
            foreach (var s in game.stars.all) foreach (var p in s.planets) if (p.lair != Lair.None) Put_(p);
            foreach (var g in M.guards) Put_(Plan(g.key));
            if (M.heart >= 0) Put_(Plan(M.heart));
        }
        bool Fits(int key) => key >= 8 && key < Stars.Many * 8 && key % 8 < game.stars.CountOf(game.stars.all[key / 8]) && game.stars.DealOf(game.stars.all[key / 8])[key % 8].kind != PlanetKind.Storm;

        /// The star that lies across from yours, and nobody's.
        static Star Across(Stars stars)
        {
            var home = stars.all[0].at;
            return stars.all.Where(s => s.people < 0 && s.id > 0 && stars.DealOf(s).Any(d => d.kind != PlanetKind.Storm)).OrderByDescending(s => (s.at - home).sqrMagnitude).First();
        }

        void First()
        {
            M.holds.Clear();
            M.strands.Clear();
            M.guards.Clear();
            var star = Across(game.stars);
            var core = game.stars.Open(star.id).planets.Where(p => p.kind != PlanetKind.Storm).OrderByDescending(p => p.radius).First();
            M.heart = core.Key;
            Put(core.Key, false);
            // Those who prayed to it live nearest.
            var pray = game.stars.all.Where(s => s.people >= 0 && Prays(game.peoples.Of(s))).OrderBy(s => (s.at - star.at).sqrMagnitude).Take(Worshippers).ToList();
            Post();
            for (int i = 0; i < AtFirst; i++) Spread(false);
            foreach (var s in pray)
            {
                int key = game.stars.WorldOf(s).Key;
                if (Of(key) is Hold h) { h.worship = true; continue; }
                // (From the nearest one that can bear another strand.)
                var from = M.holds.Where(o => TiesOf(o.key) < (o.key == M.heart ? HeartTies : Ties)).OrderBy(o => (StarOf(o.key).at - s.at).sqrMagnitude).First();
                Put(key, true);
                Tie(from.key, key);
            }
            foreach (var h in M.holds) h.grown = After[Sizes - 1];
            M.taken = 0;
        }
        /// Its two guards: each on a small world of a star near the heart, where nobody lives, and each feeds it by a strand of its own. (Also in games that were saved before there were any.)
        void Post()
        {
            var heart = HeartStar;
            for (int kind = 1; kind <= Guards; kind++)
            {
                var old = M.guards.Find(o => o.kind == kind);
                if (old != null && old.beaten) continue;
                if (old == null)
                {
                    bool May(PlanetPlan p) => p.kind != PlanetKind.Storm && p.people < 0 && !S.changed.Exists(c => c.key == p.Key);
                    var world = game.stars.all.Where(s => s.id > 0 && s.people < 0 && s != heart && !M.guards.Exists(o => o.key / 8 == s.id)).OrderBy(s => (s.at - heart.at).sqrMagnitude)
                        .Where(s => game.stars.Open(s.id).planets.Any(May)).Take(4).SelectMany(s => s.planets.Where(May)).OrderBy(p => p.radius).First();
                    M.guards.Add(old = new Guard { key = world.Key, kind = kind });
                    M.peace.RemoveAll(p => p.key == world.Key);
                }
                var h = Of(old.key) ?? Put(old.key, false);
                (h.grown, h.worship) = (After[Sizes - 1], false);
                Tie(M.heart, old.key);
            }
            Link();
        }
        /// (Pirates believe in nothing, and yours not in this.)
        static bool Prays(People p) => p.temper != Temper.Pirates && !p.yours;

        Hold Put(int key, bool worship) { var h = new Hold { key = key, worship = worship, linked = true }; M.holds.Add(h); return h; }
        void Tie(int a, int b) { if (a != b && !M.strands.Exists(s => s.Has(a) && s.Has(b))) M.strands.Add(new Strand { a = a, b = b }); }

        /// Which of them hang on the heart.
        void Link()
        {
            foreach (var h in M.holds) h.linked = false;
            var first = Of(M.heart);
            if (first == null) return;
            var todo = new Stack<Hold>();
            first.linked = true;
            todo.Push(first);
            while (todo.Count > 0)
            {
                int at = todo.Pop().key;
                foreach (var s in M.strands) if (s.Has(at) && Of(s.Other(at)) is Hold o && !o.linked) { o.linked = true; todo.Push(o); }
            }
        }

        /// The planet knows how it is with it, and its globe is drawn like that.
        void Mark(Hold h) { var p = Plan(h.key); (p.felt, p.worship, p.core, p.guard) = (h.Size, h.worship, h.key == M.heart, GuardOf(h.key)); Paint(p); }
        void Clean(int key) { var p = Plan(key); (p.felt, p.worship, p.core, p.guard) = (0, false, false, 0); Paint(p); }
        void Paint(PlanetPlan p) { if (game.system != null && p.star == game.system.star.id) game.system.Of(p).Paint(); }

        // ---------- How it spreads ----------

        /// Takes the next world. From one that is all covered, to one nearby, a little rather toward your home. (Null: there is none.)
        public Hold Spread(bool tell = true)
        {
            // (Once somebody fights it, its heart reaches out only when it has nothing left.)
            var from = M.holds.Where(h => h.linked && (h.Size >= Sizes || !tell) && TiesOf(h.key) < (h.key != M.heart ? Ties : M.freed == 0 ? HeartTies : 1)).OrderBy(_ => dice.Next()).Take(5).ToList();
            (Hold from, int key, bool old) best = (null, -1, false);
            float least = float.MaxValue;
            void Try(Hold h, int key, float v, bool old) { if (v < least) (least, best) = (v, (h, key, old)); }
            var home = game.stars.all[0].at;
            foreach (var h in from)
            {
                var star = StarOf(h.key);
                foreach (var s in game.stars.all)
                {
                    float far = (s.at - star.at).magnitude;
                    if (s.id == 0 || far > Far) continue;
                    float v = (s == star ? 17f : far) + (float)dice.NextDouble() * 11f - ((star.at - home).magnitude - (s.at - home).magnitude) * 0.35f;
                    if (v >= least) continue;
                    // (One that was cut off is found again.)
                    var lost = M.holds.Find(o => !o.linked && o.key / 8 == s.id && TiesOf(o.key) < Ties);
                    if (lost != null) { Try(h, lost.key, v, true); continue; }
                    int key = Where(s);
                    if (key >= 0) Try(h, key, v, false);
                }
            }
            if (best.from == null || !best.old && M.holds.Count >= Most) return null;
            Tie(best.from.key, best.key);
            if (best.old) { Link(); stamp++; return Of(best.key); }
            var p = Plan(best.key);
            bool folk = p.people >= 0, prays = folk && Prays(game.peoples.Of(p)) && !S.With(game.peoples.Of(p)).sworn && StarOf(best.key).seed % 4 == 0;
            var n = Put(best.key, prays);
            M.taken++;
            // Here and there two arms grow together.
            if (dice.Next(100) < 35)
            {
                var other = M.holds.Where(o => o != n && o.key != M.heart && o.linked && o.key / 8 != best.key / 8 && TiesOf(o.key) < Ties && o != best.from).OrderBy(o => (StarOf(o.key).at - StarOf(best.key).at).sqrMagnitude).FirstOrDefault();
                if (other != null && (StarOf(other.key).at - StarOf(best.key).at).magnitude < Far) Tie(other.key, best.key);
            }
            Mark(n);
            stamp++;
            if (tell) Tell(n, p);
            return n;
        }

        /// Which world of that star it takes next (-1: none).
        int Where(Star s)
        {
            var deal = game.stars.DealOf(s);
            var may = new List<int>();
            for (int i = 0; i < deal.Count; i++)
            {
                int key = s.id * 8 + i;
                if (deal[i].kind == PlanetKind.Storm || Of(key) != null || M.peace.Exists(p => p.key == key) || game.visit != null && game.visit.plan.Key == key) continue;
                // (Your towns only once you know how to help them.)
                if (M.freed == 0 && S.changed.Exists(c => c.key == key && c.houses > 0) || S.raid.On && S.raid.key == key) continue;
                may.Add(key);
            }
            if (may.Count == 0) return -1;
            if (s.people >= 0) { int theirs = game.stars.WorldOf(s).Key; if (may.Contains(theirs) && (S.With(game.peoples.Of(s)).sworn ? dice.Next(100) < 25 : true)) return theirs; may.Remove(theirs); if (may.Count == 0) return -1; }
            return may[dice.Next(may.Count)];
        }

        /// What one hears of it: only what is near, or matters to you.
        void Tell(Hold h, PlanetPlan p)
        {
            var star = StarOf(h.key);
            string n = Name(h.key);
            if (p.houses > 0) { game.hud.events.Add($"<b>The Smother</b> has reached your town on <b>{n}</b>! Now it is only a sprout: land there and burn it.", 14f, true); return; }
            if (p.people >= 0)
            {
                var who = game.peoples.Of(p);
                if (h.worship) { if (S.heard.Contains(star.id)) game.hud.events.Add($"At {star.name} {who.Those} have let <b>the Smother</b> in. They pray to it.", 11f, true); return; }
                if (S.With(who).met) { game.hud.events.Add($"<b>The Smother</b> has reached {who.Those} on <b>{n}</b>. They ask for help.", 12f, true); return; }
            }
            if (M.told < 2 && game.stars.Group(game.system.star.id, S.Reach).Contains(star.id))
            {
                M.told = 2;
                game.hud.events.Add($"<b>The Smother</b> has come to where you can reach it: {star.name}. The map (<b>M</b>) shows its strands.", 13f, true);
            }
            else if (star == game.system.star) game.hud.events.Add($"A strand of <b>the Smother</b> comes down on <b>{n}</b>.", 9f, true);
        }

        // ---------- Every moment ----------

        /// How much slower it is with the help of your allies, and with every world you have freed.
        public float Slower => 1f + 0.08f * Allies + Mathf.Min(1.5f, 0.04f * M.freed);

        public void Step(float dt)
        {
            if (M.beaten) { Die(dt); return; }
            if (game.hud != null && game.hud.lessons.On) return;
            if (M.told < 1 && S.step > 5) { M.told = 1; game.hud.events.Add("On the far side of the stars something soft and black covers world after world: <b>the Smother</b>. Somebody has to stop it.", 14f, true); }
            for (int i = M.peace.Count - 1; i >= 0; i--) if ((M.peace[i].left -= dt) <= 0f) M.peace.RemoveAt(i);
            bool less = false;
            foreach (var h in M.holds)
            {
                // (Where you stand the clock stands still.)
                if (game.visit != null && game.visit.plan.Key == h.key) continue;
                int was = h.Size;
                h.burnt = Mathf.Max(0f, h.burnt - dt / 180f);
                if (h.linked) h.grown = Mathf.Min(After[Sizes - 1], h.grown + dt); else h.grown -= dt * 1.3f;
                if (h.grown < 0f) { less = true; continue; }
                if (h.Size == was) continue;
                Mark(h);
                stamp++;
                var p = Plan(h.key);
                if (h.linked && p.houses > 0) game.hud.events.Add(h.Size >= (int)Grown.Blanket ? $"Felt covers your town on <b>{Name(h.key)}</b>. It earns nothing until it is free." : $"<b>The Smother</b> grows round your town on <b>{Name(h.key)}</b>.", 10f, true);
            }
            if (less) foreach (var h in M.holds.Where(h => h.grown < 0f).ToList()) Gone(h, Peace);
            if ((M.next -= dt / Slower) <= 0f) { M.next += Every; Spread(); }
            if (Allies > 0 && (M.help -= dt * Allies) <= 0f) { M.help = HelpEvery; Help(); }
        }

        /// An ally burns a sprout near one of their stars.
        void Help()
        {
            foreach (var b in S.bonds.Where(b => b.sworn).OrderBy(_ => dice.Next()))
            {
                var who = game.peoples.all[b.people];
                var h = M.holds.Where(o => o.Size <= (int)Grown.Patch && o.key != M.heart && game.peoples.StarsOf(who).Any(s => (s.at - StarOf(o.key).at).magnitude < Far * 1.2f)).OrderBy(o => o.grown).FirstOrDefault();
                if (h == null || game.visit != null && game.visit.plan.Key == h.key) continue;
                game.hud.events.Add($"{who.Big} have burned a sprout of the Smother on <b>{Name(h.key)}</b>.", 9f);
                Gone(h, Peace);
                return;
            }
        }

        // ---------- How it is beaten ----------

        void Gone(Hold h, float peace)
        {
            M.holds.Remove(h);
            M.strands.RemoveAll(s => s.Has(h.key));
            M.peace.RemoveAll(p => p.key == h.key);
            M.peace.Add(new SmotherSave.Peace { key = h.key, left = peace });
            Clean(h.key);
            Link();
            stamp++;
        }

        /// You have put out its knot there: the world is free. (Of the heart's world: all of it dies.)
        public void Free(PlanetPlan p)
        {
            var h = Of(p);
            if (h == null) return;
            var guard = M.guards.Find(o => !o.beaten && o.key == h.key);
            if (guard != null) guard.beaten = true;
            int size = h.Size, pays = Pays[size] + (guard != null ? GuardPays : 0), before = M.holds.Count(o => !o.linked);
            bool worship = h.worship, heart = h.key == M.heart, fed = M.strands.Exists(s => s.Has(h.key) && s.Has(M.heart));
            Gone(h, fed ? LongPeace : Peace);
            M.freed++;
            if (heart)
            {
                M.beaten = true;
                S.shells += HeartPays;
                foreach (var q in game.peoples.all) if (q.temper != Temper.Pirates) S.Please(q, 30f);
                game.hud.events.Add($"<b>The heart of the Smother is out!</b> Strand after strand it dies, on every world.  +{HeartPays:#,0} shells", 20f);
                game.hud.Won();
                game.sounds.Finish();
                game.Keep();
                return;
            }
            S.shells += pays;
            string name = guard != null ? GuardName(guard.kind) : "";
            game.hud.events.Add(guard != null ? $"<b>{char.ToUpper(name[0]) + name.Substring(1)} is beaten!</b> {p.name} is free, and the heart has {(Guarding.Any() ? "only one guard left" : "no guard any more")}.  +{pays:#,0} shells" : $"<b>{p.name}</b> is free of the Smother.  +{pays} shells", 11f);
            if (p.people >= 0)
            {
                var who = game.peoples.Of(p);
                var b = S.With(who);
                b.met = true;
                b.mood = Mathf.Max(b.mood, SpaceSave.Friend + 15f);
                game.hud.events.Add(worship ? $"{who.Big} wake up. They are ashamed, and thank you. They are your friends now." : $"{who.Big} come home again. They won't forget it: they are your friends now.", 13f);
            }
            int off = M.holds.Count(o => !o.linked) - before;
            if (off > 0) game.hud.events.Add($"{(off == 1 ? "One more world hangs" : off + " more worlds hang")} on its heart no longer. There it withers by itself.", 12f);
            if (fed && TiesOf(M.heart) == 0) M.next = Mathf.Max(M.next, Stunned);
            if (fed) { int left = TiesOf(M.heart); game.hud.events.Add(left == 0 ? "No strand feeds its heart any more. <b>Now it is open!</b> Fly there before it reaches out again." : $"{(left == 1 ? "One strand feeds" : left + " strands feed")} its heart now.", 12f, left == 0); }
            game.hud.Freed();
            game.Keep();
        }

        /// The heart is out: one world after the other, from there outward.
        void Die(float dt)
        {
            if (M.holds.Count == 0 || (dies -= dt) > 0f) return;
            dies = 0.4f;
            var from = StarOf(M.heart).at;
            var h = M.holds.OrderBy(o => (StarOf(o.key).at - from).sqrMagnitude).First();
            if (h.worship && game.peoples.Of(Plan(h.key)) is People p) S.With(p).mood = Mathf.Max(S.With(p).mood, SpaceSave.Fine);
            Gone(h, Peace);
            if (M.holds.Count == 0) { M.peace.Clear(); game.Keep(); }
        }

        // ---------- Where to go ----------

        /// The best one to free next from here: near, then whatever feeds the heart, then the heart. Only where your engine takes you (null: none is).
        public Hold Next()
        {
            if (M.beaten || M.holds.Count == 0) return null;
            var here = game.system.star;
            var open = game.stars.Group(here.id, S.Reach);
            if (!Closed) { var h = Of(M.heart); if (h != null && open.Contains(M.heart / 8)) return h; }
            Hold best = null;
            float least = float.MaxValue;
            foreach (var h in M.holds)
            {
                if (h.key == M.heart || !open.Contains(h.key / 8)) continue;
                bool feeds = M.strands.Exists(s => s.Has(h.key) && s.Has(M.heart));
                float v = (StarOf(h.key).at - here.at).magnitude + h.Size * 2f + (h.linked ? 0f : 30f) - (feeds ? M.freed > 0 ? 45f : 6f : 0f)
                    // (Its guards after whatever else feeds it, and never the first world of all.)
                    + (GuardOf(h.key) == 0 ? 0f : M.freed > 0 ? 25f : 500f);
                if (v < least) (least, best) = (v, h);
            }
            return best;
        }

        /// (To try it out, see SpaceStageGame.FeltCode.) The nearest world of this star is taken, and of such a size.
        public Hold Try(int size = 3)
        {
            var p = game.system.star.planets.Where(q => !q.home && q.kind != PlanetKind.Storm && Of(q) == null).OrderBy(q => (q.at - game.flight.at).sqrMagnitude).FirstOrDefault();
            return p == null ? null : Take(p, size, p.people >= 0 && Prays(game.peoples.Of(p)));
        }
        /// (To try out the last fight, see SpaceStageGame.BossCode.) The nearest world is the one with its heart: no strand feeds it, and its roots are burnt.
        public Hold TryBoss()
        {
            var h = Try(Sizes);
            if (h == null) return null;
            int old = M.heart;
            M.heart = h.key;
            M.strands.RemoveAll(s => s.Has(h.key));
            (h.burnt, h.worship) = (9f, false);
            foreach (var u in M.guards) u.beaten = true;
            Dress();
            foreach (var u in M.holds) Mark(u);
            if (Of(old) is Hold o) Mark(o);
            Link();
            Mark(h);
            stamp++;
            return h;
        }
        /// (To try out one of its guards.) It is on the nearest world now.
        public Hold TryGuard(int kind)
        {
            var h = Try(Sizes);
            return h == null ? null : Post(h, kind);
        }
        /// That guard is there now, and nowhere else.
        public Hold Post(Hold h, int kind)
        {
            M.guards.RemoveAll(o => o.kind == kind || o.key == h.key);
            M.guards.Add(new Guard { key = h.key, kind = kind });
            h.worship = false;
            Dress();
            foreach (var o in M.holds) Mark(o);
            stamp++;
            return h;
        }
        /// That world is taken now, with a strand from the nearest one that is.
        public Hold Take(PlanetPlan p, int size, bool worship = false)
        {
            var h = Of(p) ?? Put(p.Key, worship);
            (h.grown, h.worship) = (After[Mathf.Clamp(size, 1, Sizes) - 1], worship);
            var from = M.holds.Where(o => o != h && o.linked && o.key != M.heart).OrderBy(o => (StarOf(o.key).at - StarOf(p.Key).at).sqrMagnitude).FirstOrDefault();
            if (from != null && TiesOf(p.Key) == 0) Tie(from.key, p.Key);
            Link();
            Mark(h);
            stamp++;
            return h;
        }

        // ---------- The smombies ----------

        /// Those colors: nearly black, and the pale light of its lamps.
        public static readonly Color Black = new Color(0.1f, 0.1f, 0.115f), Dark = new Color(0.03f, 0.03f, 0.036f), Lamp = new Color(1f, 0.86f, 0.6f);
        public const int SmombieNumber = -2;
        People smombies;
        /// A people under the felt: their ships shoot at whoever comes. (Not in the list of the peoples, and nobody can talk with them.)
        public People Smombies(People p)
        {
            if (smombies != null && smombies.name == p.name + " smombies") return smombies;
            var s = new People { number = SmombieNumber, temper = Temper.Pirates, name = p.name + " smombies", plan = p.plan, body = p.body.Clone(), colour = Black };
            s.body.felted = true;
            s.ship = p.ship.Clone();
            (s.ship.main, s.ship.name) = (Black, s.name);
            return smombies = s;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Spork.SpaceStage
{
    /// Something a people wishes for, and you have promised to do.
    [Serializable]
    public class Wish
    {
        public enum Kind { Bring, Look, Letter, Band }
        /// Who wishes it.
        public int people;
        public Kind kind;
        /// Where it is to be done, on which of its worlds; what and how much of it; for whom the letter is.
        public int star, planet, good, many, to;
        public bool done;
        public bool Whole => people >= 0 && people < PeopleDesigns.Many && star >= 0 && star < Stars.Many && to >= 0 && to < PeopleDesigns.Many && good >= 0 && good < Trade.Goods && many >= 0 && many <= Trade.Room && (int)kind >= 0 && (int)kind < 4;
    }

    /// What they wish for: how it is dealt out, what it is in words, and what it pays.
    public static class Wishes
    {
        public const int Most = 3;

        /// What this people wishes for next: always the same until it is granted.
        public static Wish Next(SpaceStageGame g, People p)
        {
            var s = g.space;
            int n = s.With(p).helped;
            var dice = new System.Random(s.seed * 97 + p.number * 1013 + n * 31 + 7);
            var here = g.system.star;
            var w = new Wish { people = p.number, star = here.id, to = p.number, good = (int)p.wants };
            var open = g.stars.Group(here.id, s.Reach);
            // (No farther than about two leaps.)
            var near = g.stars.all.Where(x => x != here && open.Contains(x.id) && (x.at - here.at).magnitude < s.Reach * 1.9f).OrderBy(x => (x.at - here.at).sqrMagnitude).ToList();
            var kinds = new[] { Wish.Kind.Bring, Wish.Kind.Look, Wish.Kind.Letter, Wish.Kind.Band }.Select(k => (k, at: (k == Wish.Kind.Band ? 1.2 : 1.0) * dice.NextDouble())).OrderBy(x => x.at).Select(x => x.k).ToList();
            // (The first wish is never a fight.)
            if (n == 0) { kinds.Remove(Wish.Kind.Band); kinds.Add(Wish.Kind.Band); }
            foreach (var k in kinds)
            {
                w.kind = k;
                switch (k)
                {
                    case Wish.Kind.Bring:
                        w.many = 3 + dice.Next(3) + Mathf.Min(n, 4);
                        // (Only what somebody not too far off makes.)
                        if (g.peoples.all.Any(q => q.makes == p.wants && !s.Foe(q) && g.peoples.StarsOf(q).Any(x => open.Contains(x.id)))) return w;
                        break;
                    case Wish.Kind.Look:
                        foreach (var x in near.OrderBy(_ => dice.Next()))
                        {
                            if (s.stars.Contains(x.id) || x.people >= 0) continue;
                            (w.star, w.planet) = (x.id, dice.Next(g.stars.CountOf(x)));
                            return w;
                        }
                        break;
                    case Wish.Kind.Letter:
                        foreach (var x in near.OrderBy(_ => dice.Next()))
                        {
                            var q = g.peoples.Of(x);
                            if (q == null || q == p || s.Foe(q)) continue;
                            (w.star, w.to) = (x.id, q.number);
                            return w;
                        }
                        break;
                    case Wish.Kind.Band:
                        foreach (var x in near.OrderBy(_ => dice.Next())) if (x.people < 0) { w.star = x.id; return w; }
                        break;
                }
            }
            (w.kind, w.many, w.star) = (Wish.Kind.Bring, 3, here.id);
            return w;
        }

        public static int Pays(Wish w) => w.kind switch { Wish.Kind.Bring => 150 + w.many * 45, Wish.Kind.Band => 500, Wish.Kind.Letter => 300, _ => 350 };

        /// How they ask for it.
        public static string Ask(SpaceStageGame g, Wish w)
        {
            var x = g.stars.all[w.star];
            return w.kind switch
            {
                Wish.Kind.Bring => $"We long for {Trade.Name((Good)w.good)}. Bring us {w.many}, and we won't forget it.",
                Wish.Kind.Look => $"We always see {x.name} in the evening. Fly there, look at {World(g, w).name} from near, and tell us how it is.",
                Wish.Kind.Letter => $"We have a letter for {g.peoples.all[w.to].Those} at {x.name}. Would you take it along?",
                _ => $"Pirates lie in wait at {x.name}. Nobody of us dares to go there. Drive them off!",
            };
        }
        static PlanetPlan World(SpaceStageGame g, Wish w) { var l = g.stars.Open(w.star).planets; return l[Mathf.Clamp(w.planet, 0, l.Count - 1)]; }

        /// Is it done, so that they can thank you?
        public static bool Done(SpaceStageGame g, Wish w) => w.kind == Wish.Kind.Bring ? Trade.Has(g.space, (Good)w.good) >= w.many : w.done;

        /// (Every moment.) You have looked at the world they wanted to know of.
        public static void Look(SpaceStageGame g, PlanetPlan p)
        {
            foreach (var w in g.space.wishes)
                if (w.kind == Wish.Kind.Look && !w.done && World(g, w).Key == p.Key) { w.done = true; g.hud.events.Add($"You have seen what {g.peoples.all[w.people].Those} asked about. Tell them.", 10f); g.Keep(); }
        }

        /// For the golden line: what to do for it now.
        public static (string goal, string way, int star) Say(SpaceStageGame g, Wish w)
        {
            var p = g.peoples.all[w.people];
            var home = g.peoples.Nearest(p, g.system.star);
            if (Done(g, w)) return ("Go back to " + p.Those, "Their star is " + home.name + ".", home.id);
            var x = g.stars.all[w.star];
            switch (w.kind)
            {
                case Wish.Kind.Bring:
                {
                    var from = Maker(g, (Good)w.good);
                    return ($"Bring {p.Those} {w.many} {Trade.Name((Good)w.good)}", from.who == null ? "Ask others who makes it." : $"{from.who.Big} at {from.at.name} make it.", from.who == null ? -1 : from.at.id);
                }
                case Wish.Kind.Look: return ($"Look at {World(g, w).name}, at {x.name}", "Fly close to it, and then tell them.", x.id);
                case Wish.Kind.Letter: return ($"A letter for {g.peoples.all[w.to].Those}", $"They live at {x.name}.", x.id);
                default: return ("Drive off the pirates", $"They lie in wait at {x.name}.", x.id);
            }
        }

        /// The nearest one who makes this and will deal with you, and where.
        public static (People who, Star at) Maker(SpaceStageGame g, Good good)
        {
            (People, Star) best = (null, null);
            float least = float.MaxValue;
            var here = g.system.star;
            foreach (var q in g.peoples.all)
            {
                if (q.makes != good || g.space.Foe(q)) continue;
                var s = g.peoples.Nearest(q, here);
                if (s == null) continue;
                float d = (s.at - here.at).sqrMagnitude;
                if (d < least) (least, best) = (d, (q, s));
            }
            return best;
        }
    }

    /// You talk with somebody: what they say, and the few things you can answer.
    public class Talk
    {
        public class Choice { public string label; public Action does; public bool can = true; }

        public readonly SpaceStageGame game;
        public People who;
        /// In their town, not from ship to ship.
        public bool ground;
        public bool On => who != null;
        public string words = "", small = "";
        public readonly List<Choice> choices = new List<Choice>();
        /// How long they have been saying it, and how long you have talked.
        public float said, clock;
        /// They show how glad they are (1, and then less).
        public float glad;
        public string leave = "Goodbye";
        Action back;
        public Talk(SpaceStageGame g) => game = g;

        SpaceSave S => game.space;
        SpaceSave.Bond B => S.With(who);
        public string Feels => S.Foe(who) ? who.temper == Temper.Pirates ? "pirates" : "wronged by you" : B.mood >= SpaceSave.Friend ? "your friends" : B.tamed ? "gave up piracy" : !B.met ? "strangers" : People.Word(who.temper) + (B.mood >= SpaceSave.Fine && who.temper != Temper.Friendly ? ", but they trust you" : "");

        void Tell(string w, string s = "") { if (w != words) game.sounds.Say(who); (words, small, said) = (w, s, 0f); choices.Clear(); (leave, back) = ("Goodbye", null); }
        void May(string label, Action does, bool can = true) => choices.Add(new Choice { label = label, does = does, can = can });

        public void Open(People p, bool onGround)
        {
            (who, ground, clock, glad) = (p, onGround, 0f, 0f);
            words = "";
            if (!onGround) game.skies.Stand(p);
            game.view.looking = false;
            game.skies.held = false;
            if (S.Foe(p)) { if (p.temper == Temper.Pirates) Robbers(); else Wronged(); return; }
            if (!B.met) { Stranger(); return; }
            if (B.mood >= SpaceSave.Friend && (game.hull < 1f || game.shield < 1f)) { game.hull = game.shield = 1f; Main("Your ship looked tired. We have mended it a little."); return; }
            Main(null);
        }

        public void Choose(int i) { if (On && i >= 0 && i < choices.Count && choices[i].can) choices[i].does(); }
        /// E or Esc: one page back, or goodbye.
        public void Leave() { if (back != null) { var b = back; b(); } else Close(); }
        public void Close()
        {
            if (!On) return;
            var p = who;
            who = null;
            choices.Clear();
            game.skies.Bye(p);
        }
        public void Step(float dt) { clock += dt; said += dt; glad = Mathf.Max(0f, glad - dt * 0.7f); }

        /// Their mood changes; says so when they become your friends.
        void Please(float by)
        {
            bool was = B.mood >= SpaceSave.Friend, welcome = S.Welcome(who);
            S.Please(who, by);
            if (by > 0f) glad = 1f;
            if (!was && B.mood >= SpaceSave.Friend) game.hud.events.Add($"<b>{who.Big}</b> are your friends now. They give you better prices, and send ships when pirates come.", 12f);
            else if (!welcome && S.Welcome(who)) game.hud.events.Add($"You may land on {who.Those}' world now.".Replace("'s kin'", "'s kin's"), 9f);
        }

        // ---------- The first time ----------

        void Stranger()
        {
            Tell(who.plan.hello, who.plan.about);
            May("Greet them", Hello);
            May("Greet them, with 50 shells", () => { S.shells -= 50; S.Please(who, 8f); Hello(); }, S.shells >= 50f);
        }

        void Hello()
        {
            B.met = true;
            Please(who.temper == Temper.Proud ? 4f : who.temper == Temper.Careful ? 6f : 12f);
            game.hud.Met(who);
            game.Keep();
            Main(who.temper switch
            {
                Temper.Friendly => "Welcome! Ask us whatever you like.",
                Temper.Careful => "You greet nicely. We will see what else you do.",
                Temper.Proud => "So. You know how to greet, at least.",
                _ => "We are honest people now. Mostly.",
            });
        }

        // ---------- The first page ----------

        string Mood() => B.mood >= SpaceSave.Friend ? "Our friend! What can we do for you?" : who.temper switch
        {
            Temper.Friendly => "Good that you are here. What is it?",
            Temper.Careful => B.mood >= SpaceSave.Fine ? "It is you. Come nearer." : "Yes? What do you want?",
            Temper.Proud => B.mood >= 20f ? "You have earned a word with us." : "Be quick. We have important things to do.",
            _ => "We hardly miss the old days. What do you need?",
        };

        /// What they say of the Smother (null: nothing just now).
        string Fear()
        {
            if (game.smother.Beaten || game.smother.Count == 0) return null;
            var here = game.system.star;
            if (game.peoples.Of(here) == who && game.smother.Of(game.stars.WorldOf(here)) is Hold h)
                return h.Size >= (int)Smother.Grown.Thicket ? "The Smother has taken our world. We live in our ships now. Please, land there and burn it!" : "It is here! The Smother has come down on our world. Please, burn it before it grows!";
            // (Not every time.)
            if (B.told % 2 == 1) return null;
            if (B.sworn) return "Together against the Smother! What do you need?";
            float far = game.smother.Holds.Min(x => (game.stars.all[x.key / 8].at - here.at).magnitude);
            return far < 14f ? "Did you see that black star? The Smother is so near now. We hardly sleep." : B.mood >= SpaceSave.Fine ? "We are afraid of the Smother. If you fight it, we want to help." : null;
        }

        /// They fight beside you from now on.
        void Join()
        {
            B.sworn = true;
            Please(5f);
            game.hud.Allied();
            game.hud.events.Add($"<b>{who.Big}</b> have joined you against the Smother. They burn its sprouts, and send a fighter along when you land where it is.", 13f);
            game.Keep();
            Main(who.temper switch
            {
                Temper.Friendly => "Of course we will! Nobody should have to do that alone.",
                Temper.Careful => "We are afraid. But we are more afraid of doing nothing. We will come.",
                Temper.Proud => "We were waiting for somebody brave enough to ask. We fight.",
                _ => "Nothing left to take, once that thing is done. All right, we are in.",
            });
        }

        void Main(string first)
        {
            Tell(first ?? Fear() ?? Mood());
            var letter = S.wishes.Find(w => w.kind == Wish.Kind.Letter && w.to == who.number && !w.done);
            var mine = S.wishes.Find(w => w.people == who.number);
            if (letter != null) May("Hand over the letter", () => Letter(letter));
            else if (mine != null && Wishes.Done(game, mine)) May(mine.kind == Wish.Kind.Bring ? $"Here are your {mine.many} {Trade.Name((Good)mine.good)}" : "It is done", () => Grant(mine));
            else May(mine != null ? "What was it you wished for?" : "What do you wish for?", () => Asked(mine));
            May("Let us trade", () => Market(null));
            May("What do you know?", Know);
            if (!B.sworn && B.mood >= SpaceSave.Fine && !game.smother.Beaten) May("Join us against the Smother", Join);
            else if (who.temper == Temper.Proud && B.mood < 40f && !ground) May("Fight a duel with us", Duel, !game.skies.fighting);
            else May("Take 100 shells as a gift", Gift, S.shells >= 100f);
        }

        void Gift()
        {
            S.shells -= 100;
            float by = who.temper switch { Temper.Friendly => 14f, Temper.Careful => 12f, Temper.Proud => 7f, _ => 12f };
            // (Whoever has a lot of your shells is less impressed.)
            Please(B.mood >= SpaceSave.Friend ? by * 0.4f : by);
            Main(who.temper == Temper.Proud ? "We take it. That doesn't make us servants." : B.mood >= SpaceSave.Friend ? "You shouldn't have! But thank you." : "For us? Just like that? Thank you.");
        }

        void Duel()
        {
            var p = who;
            Close();
            game.skies.Duel(p);
        }

        // ---------- Wishes ----------

        void Asked(Wish mine)
        {
            var w = mine ?? Wishes.Next(game, who);
            if (mine == null && who.temper == Temper.Proud && B.mood < 0f) { Main("We wish for nothing from you."); return; }
            Tell(Wishes.Ask(game, w), $"They will thank you with {Wishes.Pays(w)} shells.");
            (leave, back) = ("Back", () => Main(null));
            if (mine != null) { May("I am still at it", () => Main(null)); May("I can't do it after all", () => { S.wishes.Remove(mine); S.Please(who, -5f); Main("A pity. Somebody else will do it."); }); return; }
            bool room = S.wishes.Count < Wishes.Most;
            May(room ? "I will do it" : "I have promised three things already", () =>
            {
                S.wishes.Add(w);
                if (w.star != game.system.star.id) S.Hear(w.star);
                var (_, _, star) = Wishes.Say(game, w);
                bool knows = false;
                if (star >= 0) { S.Hear(star); if (game.Course == null && game.stars.NextOn(game.system.star, game.stars.all[star], S.Reach) is Star next) { S.course = next.id + 1; knows = true; } }
                Please(3f);
                game.Keep();
                Main(knows ? "Wonderful! Your ship already knows the way." : "Wonderful! We marked it on your map.");
            }, room);
            May("Not now", () => Main(null));
        }

        void Grant(Wish w)
        {
            if (w.kind == Wish.Kind.Bring) S.hold[w.good] -= w.many;
            S.wishes.Remove(w);
            int pays = Wishes.Pays(w);
            S.shells += pays;
            B.helped++;
            Please(w.kind == Wish.Kind.Band ? 45f : 35f);
            game.hud.events.Add($"A wish granted.  +{pays} shells", 8f);
            game.hud.Granted();
            game.Keep();
            Main(w.kind switch { Wish.Kind.Bring => "That smell! That sound! We thank you.", Wish.Kind.Look => "So that is how it looks there. We will tell our children.", _ => "You really did it. We will sing about it." });
        }

        void Letter(Wish w)
        {
            var from = game.peoples.all[w.people];
            S.wishes.Remove(w);
            int pays = Wishes.Pays(w);
            S.shells += pays;
            S.With(from).helped++;
            S.Please(from, 35f);
            Please(20f);
            game.hud.events.Add($"The letter has arrived. {from.Big} will hear of it.  +{pays} shells", 9f);
            game.hud.Granted();
            game.Keep();
            Main($"From {from.Those}! They write... they write that you are kind.");
        }

        // ---------- Trade ----------

        void Market(string first)
        {
            int buy = Trade.Buys(who, S), pays = Trade.Pays(who, who.wants, S), have = Trade.Has(S, who.wants), room = Harbor.Room(S) - Trade.Load(S), can = Mathf.Min(room, Mathf.FloorToInt(S.shells / buy));
            Tell(first ?? $"We make {Trade.Name(who.makes)}. We would love some {Trade.Name(who.wants)}.", $"In your hold: {Trade.Hold(S)}  ·  room for {room} more  ·  {Mathf.FloorToInt(S.shells):#,0} shells");
            (leave, back) = ("Back", () => Main(null));
            void Buy(int n) => May($"Buy {(n == 1 ? "one" : "five")}: {buy * n} shells", () => { int got = Trade.Buy(who, S, n); if (got > 0 && B.mood < SpaceSave.Fine) S.Please(who, 1f); Market(got > 0 ? "Handle it with care." : "You can't carry any more."); }, can >= n);
            Buy(1);
            Buy(5);
            May(have > 0 ? $"Sell {have} {Trade.Name(who.wants)}: {have * pays} shells" : $"They pay {pays} for {Trade.Name(who.wants)}", () => { int n = have; Trade.Sell(who, who.wants, S); Please(Mathf.Min(8f, n)); game.Keep(); Market("Oh, how fine! We take all of it."); }, have > 0);
            int others = 0, brings = 0;
            for (int i = 0; i < Trade.Goods; i++) if ((Good)i != who.wants) { int n = Trade.Has(S, (Good)i); others += n; brings += n * Trade.Pays(who, (Good)i, S); }
            May(others > 0 ? $"Sell the rest ({others}): {brings} shells" : "Nothing else to sell", () => { for (int i = 0; i < Trade.Goods; i++) if ((Good)i != who.wants) Trade.Sell(who, (Good)i, S); Market("Well, if you don't need it."); }, others > 0);
        }

        // ---------- What they know ----------

        void Know()
        {
            int n = B.told++;
            var here = game.system.star;
            string say = null;
            var near = game.stars.all.Where(x => x != here && (x.at - here.at).magnitude < 26f).OrderBy(x => (x.at - here.at).sqrMagnitude).ToList();
            for (int i = 0; i < 5 && say == null; i++)
                switch ((n + i) % 5)
                {
                    case 0:
                        var (who_, at) = Wishes.Maker(game, who.wants);
                        if (who_ != null) { S.Hear(at.id); say = $"{Capital(Trade.Name(who.wants))} comes from {who_.Those} at {at.name}. If you bring us some, we pay well."; }
                        break;
                    case 1:
                        var w = near.Select(x => x.people < 0 && !S.stars.Contains(x.id) ? game.stars.Open(x.id).planets.Find(p => p.wonder != Wonder.None) : null).FirstOrDefault(p => p != null);
                        if (w != null) { S.Hear(w.star); say = $"At {game.stars.all[w.star].name} there is a world called {w.name}. {Sight(w.wonder)}"; }
                        break;
                    case 2:
                        var band = near.FirstOrDefault(x => game.peoples.Of(x) is People p && p.temper == Temper.Pirates && S.Foe(p));
                        if (band != null) { S.Hear(band.id); say = $"Stay away from {band.name}. {game.peoples.Of(band).Big} live there, and they take what they want."; }
                        break;
                    case 3:
                        var other = near.FirstOrDefault(x => x.people >= 0 && !S.heard.Contains(x.id));
                        if (other != null) { var p = game.peoples.Of(other); S.Hear(other.id); say = $"At {other.name} live {p.Those}. {p.plan.about}"; }
                        break;
                    default:
                        say = game.smother.Beaten ? "Far out the stars are singing again. That is your doing." : $"Far out, at {game.smother.HeartStar.name}, beats the heart of the Smother. Strands feed it. Cut them all, and it can be put out. Some pray to it. They are smombies now.";
                        break;
                }
            Tell(say, "It is marked on your map.");
            if (say.StartsWith("Far out")) small = "";
            (leave, back) = ("Back", () => Main(null));
            May("Tell me more", Know);
            May("Thank you", () => Main(null));
        }
        static string Capital(string s) => char.ToUpper(s[0]) + s.Substring(1);
        static string Sight(Wonder w) => w switch
        {
            Wonder.Floating => "There the rocks float in the air.", Wonder.Bones => "Bones lie there, as long as a street.", Wonder.Ruins => "Somebody built there, long before all of us.",
            Wonder.Geysers => "There the ground spits hot water as high as a tower.", Wonder.Great => "One single plant grows there, bigger than our town.", _ => "There the sky dances.",
        };

        // ---------- Those who are angry ----------

        public int Toll => 150 + S.bands * 50;
        void Robbers()
        {
            Tell("Your shells or your ship. We are not picky.", who.plan.about);
            leave = "Never";
            int has = Mathf.FloorToInt(S.shells), pays = Mathf.Min(Toll, has);
            May(has >= Toll ? $"Pay {Toll} shells, and they go" : $"You have only {has} shells. Give them all", () =>
            {
                S.shells -= pays;
                game.skies.Truce();
                Tell("A pleasure. Until next time!");
                leave = "Hm";
            });
        }

        void Wronged()
        {
            Tell("You shot at us. We had done nothing to you.", "");
            May("Say sorry, and give 200 shells", () =>
            {
                S.shells -= 200;
                B.mood = 0f;
                glad = 1f;
                game.skies.Truce();
                game.Keep();
                Main("...All right. Everybody makes mistakes. Don't make this one again.");
            }, S.shells >= 200f);
        }
    }
}

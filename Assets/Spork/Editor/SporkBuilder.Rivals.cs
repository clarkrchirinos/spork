using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.ModernWarStage;
using Spork.UI;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The other civilizations of the modern war stage: who they are, what they do by themselves, and the three ways to win them.
    public static partial class SporkBuilder
    {
        const string RivalCheck = "[Spork] Rivals check, ";

        /// Check: in a hundred new games nobody is dealt twice, and everybody has a character, a friend, a rival and a city with a name of its own.
        [MenuItem("Spork/Check Civ Deal")]
        public static void CheckCivDeal()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(RivalCheck + "deal: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                int twice = 0, kinds = 0, lonely = 0, peaceful = 0, both = 0, names = 0, alike = 0;
                float ones = 0f, nearest = 9f;
                for (int map = 1; map <= 100; map++)
                {
                    var civs = PretendWorld.Deal(map);
                    if (civs.Count != 12 || civs.Select(c => JsonUtility.ToJson(c.creature.design)).Distinct().Count() != 12 || civs.Select(c => c.Name).Distinct().Count() != 12) twice++;
                    if (civs.GroupBy(c => c.character).Any(k => k.Count() != 3) || civs.Select(c => c.character).Distinct().Count() != 4) kinds++;
                    foreach (var c in civs)
                    {
                        int friends = civs.Count(o => c.Likes(o.id)), foes = civs.Count(o => c.Hates(o.id));
                        if (friends != 1 || !civs.Exists(o => c.Likes(o.id) && o.Likes(c.id))) lonely++;
                        if (foes < 1 || foes > 2) peaceful++;
                        if (foes == 1) ones++;
                        if (civs.Exists(o => c.Likes(o.id) && c.Hates(o.id))) both++;
                    }
                    var taken = new HashSet<string>();
                    var dice = new System.Random(map * 13 + 5);
                    for (int i = 0; i < 20; i++) if (!taken.Add(CityNames.Make(dice, taken))) names++;
                    if (taken.Select(n => n.Substring(0, 3)).Distinct().Count() < 18) alike++;
                    if (map <= 3) Debug.Log(RivalCheck + "deal: for example " + string.Join(", ", taken.Take(10)) + "; " + string.Join(", ", civs.Take(4).Select(c => $"{c.Name} ({c.character})")));
                }
                var colours = CivFlags.Colours;
                for (int i = 0; i < colours.Length; i++) for (int k = i + 1; k < colours.Length; k++) nearest = Mathf.Min(nearest, ((Vector4)colours[i] - (Vector4)colours[k]).magnitude);
                Say(twice == 0, "in 100 games no creature and no name is there twice");
                Say(kinds == 0, "three of each of the four characters");
                Say(lonely == 0 && peaceful == 0 && both == 0, $"everybody has one ally who likes them back, and one or two rivals ({ones / 1200f:0%} have only one)");
                Say(names == 0 && alike == 0, "the cities' names are all different, and don't begin alike");
                Say(nearest > 0.2f, $"the two colours most alike are {nearest:0.00} apart");
                Say(JsonUtility.ToJson(PretendWorld.Deal(7)[3].ToSave()) == JsonUtility.ToJson(PretendWorld.Deal(7)[3].ToSave()), "the same island is dealt the same");
            }
            catch (System.Exception) { fails++; throw; }
            finally { Debug.Log(RivalCheck + "deal: " + (fails == 0 ? "PASSED" : $"FAILED ({fails} wrong)")); }
        }

        /// A sea with only the sums of it: twelve cities, seven free places, and yours.
        static Minds OnPaper(int seed)
        {
            var dice = new System.Random(seed);
            var plan = SeaPlan.For(1 + seed % 6);
            var spots = new List<Minds.Spot> { new Minds.Spot { at = plan.at[0], owner = 0 } };
            for (int i = 0, civ = 1; i < 7; i++)
                for (int k = 0; k < (i == 0 ? 1 : 3); k++)
                {
                    float a = (float)dice.NextDouble() * 6.283f;
                    bool free = i == 0 || k == 2;
                    spots.Add(new Minds.Spot { at = plan.at[i] + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 130f, isle = i, owner = free ? -1 : civ++, closed = i == 0, walls = 0.8f + 0.05f * dice.Next(12) });
                }
            return new Minds(PretendWorld.Deal(seed), spots, seed);
        }

        /// Check: a hundred games play themselves for three hours, without you. Nobody wins them, and nobody stands still.
        [MenuItem("Spork/Check Civs Alone")]
        public static void CheckCivsAlone()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(RivalCheck + "alone: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                const int games = 100, hours = 3;
                var free = new float[hours]; var alive = new float[hours]; var most = new float[hours]; var events = new float[hours];
                int five = 0, dull = 0, fewest = 12, early = 0, quiet = 0;
                var held = new Dictionary<Character, float>();
                var hits = new Dictionary<Character, float>();
                float settled = 0f, takes = 0f, wooed = 0f, raids = 0f, helps = 0f, trades = 0f, first = 0f, longest = 0f;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int n = 0; n < games; n++)
                {
                    var m = OnPaper(n + 1);
                    float last = 0f, begun = -1f, gap = 0f;
                    void Now() { gap = Mathf.Max(gap, m.clock - last); last = m.clock; if (begun < 0f) begun = m.clock; }
                    m.founded = (s, c) => Now();
                    m.taken = (s, to, from, force) => Now();
                    m.driven = p => Now();
                    m.arrived = p => { if (p.aim == Minds.Aim.Raid || p.aim == Minds.Aim.Take) { var ch = m.Of(p.civ).character; hits[ch] = hits.TryGetValue(ch, out float h) ? h + 1f : 1f; } };
                    for (int h = 0; h < hours; h++)
                    {
                        int before = m.settled + m.takes + m.wooed + m.raids;
                        for (int i = 0; i < 1800; i++) m.Step(2f);
                        free[h] += m.spots.Count(s => s.owner == -1 && !s.closed) / (float)games;
                        var counts = m.civs.Select(c => m.Count(c.id)).ToList();
                        alive[h] += counts.Count(c => c > 0) / (float)games;
                        most[h] = Mathf.Max(most[h], counts.Max());
                        events[h] += (m.settled + m.takes + m.wooed + m.raids - before) / (float)games;
                        if (counts.Max() > Minds.MostCities) five++;
                        if (m.settled + m.takes + m.wooed + m.raids == before) dull++;
                        fewest = Mathf.Min(fewest, counts.Count(c => c > 0));
                    }
                    if (begun < 420f) early++;
                    if (gap > 2400f) quiet++;
                    longest = Mathf.Max(longest, gap);
                    first += begun / games / 60f;
                    foreach (var c in m.civs) held[c.character] = (held.TryGetValue(c.character, out float x) ? x : 0f) + m.Count(c.id) / 300f;
                    settled += m.settled / (float)games; takes += m.takes / (float)games; wooed += m.wooed / (float)games; raids += m.raids / (float)games; helps += m.helps / (float)games; trades += m.trades / (float)games;
                }
                Debug.Log(RivalCheck + $"alone: {games} games of {hours} hours in {watch.Elapsed.TotalSeconds:0.0} s. In each: {settled:0.0} cities founded, {takes:0.0} taken, {wooed:0.0} won over, {raids:0.0} raids, {helps:0.0} times an ally helped, {trades:0} trips of traders");
                for (int h = 0; h < hours; h++) Debug.Log(RivalCheck + $"alone: after {h + 1} h: {free[h]:0.0} places still free, {alive[h]:0.0} of 12 still have a city, the largest ever has {most[h]}, {events[h]:0.0} things happened in that hour");
                Debug.Log(RivalCheck + "alone: at the end each has " + string.Join(", ", held.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value:0.0}")) + "; attacks: " + string.Join(", ", hits.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value / games:0.0}")));
                Say(five == 0, $"nobody ever has more than {Minds.MostCities} cities");
                Say(fewest >= 5 && alive[hours - 1] >= 7f, $"nobody wins without you: at least {fewest} are left after {hours} hours in every game");
                Say(dull == 0 && quiet <= 5, $"something happens in every hour of every game (the longest pause was {longest / 60f:0} min; in {quiet} games one was over 40 min)");
                Say(early == 0 && first < 30f, $"the first city changes after {first:0} min, and never in the first seven");
                Say(free[0] > 0.8f && free[0] < 4.5f, "after an hour there is still a free place for you, but not all of them");
                Say(hits[Character.Fierce] > 1.6f * hits[Character.Careful] && hits[Character.Fierce] > hits[Character.Trading], "the fierce ones attack the most, the careful ones the least");
                Say(helps > 1f && trades > 10f, "allies help each other, and trade");
            }
            catch (System.Exception) { fails++; throw; }
            finally { Debug.Log(RivalCheck + "alone: " + (fails == 0 ? "PASSED" : $"FAILED ({fails} wrong)")); }
        }
        static Civ Peaceful(ModernWarGame g, System.Func<Civ, bool> which = null) => g.civs.all.First(c => !c.war && (which == null || which(c)));
        static ModernWarStage.Town TownOf(ModernWarGame g, Civ c) => g.towns.all.Find(t => t.Owner == c.id);

        /// Check: they remember what you do and say why, friends and rivals see it, allies come to help, and angry ones raid.
        [MenuItem("Spork/Check Civs")]
        public static void CheckCivs()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(RivalCheck + "minds: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var g = WithYard(5, 1);
                var h = WithHarbour(g);
                var cs = g.civs;
                var f = g.fleet;
                g.hud.canvas.enabled = true;
                Say(cs.all.Count == 12 && g.towns.all.Count == 13 && cs.all.All(c => cs.Cities(c.id) == 1) && cs.all.Count(c => c.war) == 1 && cs.Of(cs.Lookout).character == Character.Fierce, $"twelve with one city each, only the {cs.Of(cs.Lookout).Name} with their lookout are at war with you");
                Say(cs.all.All(c => c.Why().Count >= 1 && c.Why().Count <= 3) && cs.all.GroupBy(c => c.character).OrderBy(k => k.Key).Select(k => k.Average(c => c.Mood)).ToList() is var moods && moods[3] < moods[0] && moods[3] < moods[1], "each says in one to three lines what it thinks of you, and the fierce like you least");

                // The reasons are the sums.
                var one = Peaceful(g, c => cs.all.Any(o => o.Hates(c.id) && !o.war));
                var rival = cs.all.First(o => o.Hates(one.id) && !o.war);
                float was = one.Mood, theirs = rival.Mood;
                cs.Did(Deed.Feast, one.id);
                Say(one.Mood > was && rival.Mood < theirs && one.Why().Any(w => w.Contains(Civ.InfoOf(Deed.Feast).says)) && rival.Mind(Deed.WithRivals), $"a feast: the {one.Name} {was:0.00} -> {one.Mood:0.00} ({string.Join(" / ", one.Why())}); their rivals {theirs:0.00} -> {rival.Mood:0.00}");
                float sum = one.mind.Sum(m => m.much);
                Say(Mathf.Abs(Mathf.Clamp(sum, -1f, 1f) - one.Mood) < 0.001f, "the face is the sum of what they remember");
                for (int i = 0; i < 200; i++) foreach (Deed d in System.Enum.GetValues(typeof(Deed))) one.Remember(d);
                Say(one.mind.All(m => Mathf.Abs(m.much) <= Mathf.Abs(Civ.InfoOf((Deed)m.deed).most) + 0.001f), "nothing counts for more than its most, however often you do it");
                one.mind.Clear(); one.Remember(Deed.Nature);

                // War, and what the others say to it.
                var foe = Peaceful(g, c => c != one && cs.all.Any(o => o.Likes(c.id) && !o.war) && cs.all.Any(o => o.Hates(c.id) && !o.war));
                var ally = cs.all.First(o => o.Likes(foe.id) && !o.war);
                var enemy = cs.all.First(o => o.Hates(foe.id) && !o.war);
                float a = ally.Mood, e = enemy.Mood;
                var place = TownOf(g, foe);
                Say(g.towns.HallOf(place).calm && f.forts.Where(x => x.town == place).All(x => x.calm), "as long as there is peace nobody there shoots");
                var tank = f.Add(g.data.modern.book[0], f.ways.On(place.isle).Snap(place.At + Vector3.back * 40f, 0), 0f, 0);
                float whole = tank.strength;
                Pass(g, 8f);
                Say(tank.strength >= whole && place.guards.Count == 0, "a vehicle of yours can stand beside their city");
                g.orders.picked.Clear();
                g.orders.picked.Add(tank);
                Say(cs.Come(g.orders.picked, place) && !foe.war && !cs.Come(g.orders.picked, place), "one click with weapons warns, the second begins the war: " + g.hud.events.Last);
                g.orders.Attack(g.towns.HallOf(place));
                Say(foe.war && ally.Mood < a && enemy.Mood > e && !g.towns.HallOf(place).calm, $"war with the {foe.Name}: their ally {a:0.00} -> {ally.Mood:0.00}, their rival {e:0.00} -> {enemy.Mood:0.00}");
                Pass(g, 35f);
                Say(!tank.Alive || tank.strength < whole, $"and they defend themselves ({tank.strength:0} of {whole:0}, {Flat(tank.at, place.At):0} m away, {tank.order}, {place.guards.Count} guards, {place.towers.Count(x => x.Stands)} towers)");
                int price = Winning.Peace(foe, 1);
                g.Shells = price - 1;
                Say(!cs.MakePeace(foe) && cs.WhyNoPeace(foe).Contains("1 more"), "no peace without shells: " + cs.WhyNoPeace(foe));
                g.Shells = 120000;
                Say(cs.MakePeace(foe) && !foe.war && foe.truce > 500f && g.Shells == 120000 - price && !cs.Hostile(foe.id) && g.towns.HallOf(place).calm, $"peace for {price} shells, and it holds");
                foreach (var v in f.yours.ToList()) f.Remove(v);
                Pass(g, 30f);

                // Raids come from those who are angry.
                var lookout = cs.Of(cs.Lookout);
                foreach (var c in cs.all) { c.war = false; c.truce = 0f; c.mind.Clear(); }
                int before = g.data.modern.raids;
                g.raids.Start();
                Say(!g.raids.Going && g.raids.raiders.Count == 0, "nobody angry, nobody comes");
                foe.mind.Clear();
                for (int i = 0; i < 6; i++) foe.Remember(Deed.City);
                var friend = Peaceful(g, c => c != foe);
                friend.Remember(Deed.Feast, 9f); friend.Remember(Deed.Help, 9f);
                Say(friend.Mood >= Civ.Fond && foe.Mood <= Civ.Angry, $"now the {foe.Name} are {Civ.Moods[foe.Face]}, and the {friend.Name} are {Civ.Moods[friend.Face]}");
                g.raids.Start();
                Say(g.raids.raiders.Count > 0 && g.raids.raiders.All(v => v.side == foe.id) && foe.war, $"{g.raids.raiders.Count} of the {foe.Name} come: " + g.hud.events.Last);
                float wait = 0f;
                for (; wait < 60f && cs.Helping == 0; wait += 0.1f) g.Step(0.1f);
                Say(cs.Helping == 2 && f.others.Count(v => v.helps) == 3, $"after {wait:0} s your friends send two vehicles on a boat");
                bool shot = false;
                for (wait = 0f; wait < 400f && (g.raids.Going || cs.Helping > 0); wait += 0.1f) { g.Step(0.1f); shot |= f.others.Any(v => v.helps && v.target != null && v.target.side == foe.id); if (f.others.Any(v => v.helps && v.target != null && v.target.side == 0)) { Say(false, "a helper shoots at you"); break; } }
                Say(shot, "they fight the raiders, and never you");
                Say(!g.raids.Going && cs.Helping == 0, $"after {wait:0} s all is over");
                Pass(g, 90f);
                Say(!f.others.Exists(v => v.helps), "and they are home again");

                // A boat that has lost its way.
                var mine = f.Add(g.data.modern.boats[0], f.ways.Afloat(h.at), 0f, 0);
                Say(cs.LoseBoat() && cs.lost != null && Flat(cs.lost.at, g.city.at) < 420f, "a boat has lost its way: " + g.hud.events.Last);
                if (cs.lost != null)
                {
                    var whose = cs.Of(cs.lost.side);
                    float mood = whose.Mood;
                    f.Send(new List<Vehicle> { mine }, cs.lost.at);
                    for (wait = 0f; wait < 90f && !whose.Mind(Deed.LostBoat); wait += 0.1f) g.Step(0.1f);
                    Say(whose.Mood > mood && wait < 90f, $"after {wait:0} s it is found, and the {whose.Name} think {mood:0.00} -> {whose.Mood:0.00} of you");
                }

                // Somebody else is attacked, and you help.
                var victim = Peaceful(g, c => c != foe && !c.war && cs.all.Any(o => o.Hates(c.id)));
                var raider = cs.all.First(o => o.Hates(victim.id));
                var spot = TownOf(g, victim);
                cs.minds.Force(raider, TownOf(g, raider).spot, spot.spot, 2f);
                Pass(g, 1f);
                var help = LandAt(g, spot, 5);
                foreach (var v in help) { v.at = f.ways.On(spot.isle).Snap(spot.At + Quaternion.Euler(0f, help.IndexOf(v) * 40f, 0f) * Vector3.back * 34f, 0); }
                victim.war = false;
                Pass(g, 1f);
                Say(cs.Besieged(spot) && f.forts.Where(x => x.town == spot && x.Stands).All(x => x.helps), $"you are near when {spot.Name} is attacked: the attackers are there, and its towers are with you");
                float liked = victim.Mood;
                foreach (var v in help) v.strength = v.most *= 3f;
                for (wait = 0f; wait < 200f && cs.Besieged(spot); wait += 0.1f)
                {
                    g.Step(0.1f);
                    var next = f.others.Find(v => v.Stands && v.side == raider.id && Flat(v.at, spot.At) < 90f);
                    if (next != null) foreach (var v in help) if (v.Alive && v.target == null) f.Attack(new List<Vehicle> { v }, next);
                }
                Say(victim.Mood > liked && !victim.war && spot.Owner == victim.id, $"after {wait:0} s it is saved: {liked:0.00} -> {victim.Mood:0.00}. " + g.hud.events.Last);

                // All of it is remembered.
                g.Gather();
                var copy = JsonUtility.FromJson<ModernSave>(JsonUtility.ToJson(g.data.modern));
                Say(copy.civs.Count == 12 && copy.civs.Select((s, i) => Mathf.Abs(Civ.Of(s, i + 1).Mood - cs.all[i].Mood)).Max() < 0.001f && copy.places.Count == g.pretend.cities.Count, "saved with everything they think");
            }
            catch (System.Exception) { fails++; throw; }
            finally { Tidy(); Debug.Log(RivalCheck + "minds: " + (fails == 0 ? "PASSED" : $"FAILED ({fails} wrong)")); }
        }

        /// Check: a city of each character is won in each of the three ways, also with a change of mind half way.
        [MenuItem("Spork/Check Three Ways")]
        public static void CheckThreeWays()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(RivalCheck + "ways: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var g = WithYard(4);
                var h = WithHarbour(g);
                var cs = g.civs;
                var f = g.fleet;
                g.hud.canvas.enabled = true;
                // (Nobody else interferes meanwhile.)
                foreach (var c in cs.all) (c.force, c.shells) = (0f, 0f);
                var card = g.hud.card;

                // By trade.
                var trader = Peaceful(g, c => c.character == Character.Trading);
                var t = TownOf(g, trader);
                card.Open(t);
                Say(card.IsOpen && !card.TradeButton.interactable && card.WarButton.interactable && !card.FriendButton.interactable, "a click on a city: it can't be bought yet. " + card.Words(1));
                var boat = f.Add(g.data.modern.boats[0], f.ways.Afloat(h.at), 0f, 0);
                Say(cs.Come(new List<Vehicle> { boat }, t) && cs.Busy(boat), "a boat with a deck trades: " + g.hud.events.Last);
                g.Shells = 4000;
                float time = 0f;
                for (; time < 1500f && t.trips < 1f; time += 0.1f) g.Step(0.1f);
                Say(t.trips == 1f && time < 600f, $"the first trip took {time:0} s and brought {Civs.Brings(t, f.Haven)} shells");
                // (It is remembered who trades with whom.)
                g.Gather();
                Say(g.data.modern.vehicles.Any(v => v.trade == t.place.index + 1), "saved, too");
                for (; time < 3000f && t.trips < Winning.Trips(trader); time += 0.1f) g.Step(0.1f);
                Say(cs.WhyNotSold(t) == null || cs.WhyNotSold(t).Contains("shells"), $"after {t.trips:0} trips in {time / 60f:0} min they would sell it for {Winning.Price(t, trader)} shells");
                g.Shells = 200000;
                card.Open(t);
                Say(card.TradeButton.interactable, "the button for it can be pressed");
                float content = CityMoney.Feeling(t.content);
                card.TradeButton.onClick.Invoke();
                Say(t.Owner == 0 && CityMoney.Feeling(t.content) == 2 && !cs.Busy(boat) && !card.IsOpen, $"bought: {t.Name} is yours, its people are {CityMoney.Feels[CityMoney.Feeling(t.content)]}");
                Say(g.cities.Count == 2 && g.cities[1].old != null, "and it can be built in");

                // By friendship.
                var careful = Peaceful(g, c => c.character == Character.Careful && cs.Cities(c.id) > 0);
                t = TownOf(g, careful);
                var ways = f.ways.On(t.isle);
                var horn = new Design { name = "horn", main = Color.yellow }; horn.Put("wheels"); horn.Put("horn");
                var basket = new Design { name = "basket", main = Color.yellow }; basket.Put("wheels"); basket.Put("gifts");
                var us = new List<Vehicle>();
                foreach (var d in new[] { horn, basket }) us.Add(f.Add(d, ways.Snap(t.At + Vector3.back * 40f + Vector3.right * us.Count * 5f, 0), 0f, 0));
                Say(us.All(v => v.n.Kind), "one with a horn and one with baskets");
                int days = 0;
                for (; days < 8 && !cs.WouldJoin(careful); days++)
                {
                    cs.Come(us, t);
                    Pass(g, 100f);
                    if (days % 2 == 0) { Say(cs.GiveFeast(t), $"day {days + 1}: a feast, {careful.Mood:0.00}, {Civ.Moods[careful.Face]}"); }
                    Say(cs.WhyNoFeast(t) == null || days % 2 == 1 || cs.WhyNoFeast(t).Contains("today"), "only one a day");
                    g.data.modern.days++;
                    g.Step(0.1f);
                }
                Say(cs.WouldJoin(careful) && days >= 2, $"after {days} days they want to join: " + string.Join(" / ", careful.Why()));
                Pass(g, 1f);
                card.Open(t);
                Say(card.FriendButton.interactable && card.Words(2).Contains("join"), "the card says so");
                card.FriendButton.onClick.Invoke();
                Say(t.Owner == 0 && cs.Cities(careful.id) == 0 && CityMoney.Feeling(t.content) == 3 && t.place.flies != t.place.first, "they are yours, and happy: " + g.hud.events.Last);
                foreach (var v in us) f.Remove(v);

                // Half trade, half war: the changed mind counts.
                var third = Peaceful(g, c => c.character == Character.Flying && cs.Cities(c.id) > 0);
                t = TownOf(g, third);
                t.trips = 3f;
                g.Shells = 200000;
                Say(Mathf.Abs(Winning.Traded(t, third) - 0.5f) < 0.01f && Winning.Fought(t) < 0.01f, "half way by trade");
                // (The strongest of all, with aircraft among its guards: seven of them only sometimes do it.)
                var army = LandAt(g, t, 10);
                Say(third.war, "then you come with weapons");
                float took = Storm(g, t, army);
                Say(t.Owner == 0 && CityMoney.Feeling(t.content) == 0, $"and take it in {took:0} s. Its people are {CityMoney.Feels[CityMoney.Feeling(t.content)]} ({t.content:0.00}), it is owned by {t.Owner}");

                // Half war, then friends.
                var last = cs.all.First(c => c.character == Character.Trading && !c.war && cs.Cities(c.id) > 0);
                t = TownOf(g, last);
                var some = LandAt(g, t, 6);
                var tower = t.towers.First(x => x.Stands);
                f.Attack(some, tower);
                string trouble = null;
                Follow(g, 150f, () => !tower.Stands, ref trouble);
                Say(Winning.Fought(t) > 0.1f && last.Mood < 0f, $"a war half way: {Winning.Fought(t):0.00} broken, they think {last.Mood:0.00} of you");
                g.Shells = 200000;
                Say(cs.MakePeace(last), "peace");
                foreach (var v in some) if (v.Alive) f.Remove(v);
                foreach (var d in new[] { horn, basket }) f.Add(d, f.ways.On(t.isle).Snap(t.At + Vector3.back * 38f + Vector3.right * f.yours.Count * 5f, 0), 0f, 0);
                us = f.yours.FindAll(v => v.n.Kind);
                for (days = 0; days < 20 && !cs.WouldJoin(last); days++) { cs.Come(us, t); Pass(g, 70f); cs.GiveFeast(t); g.data.modern.days++; g.Shells = 200000; Pass(g, 0.2f); }
                Say(cs.Join(last) && t.Owner == 0, $"{days} days later they are friends after all");

                // The fierce keep their last city.
                var fierce = cs.all.First(c => c.character == Character.Fierce && !c.war);
                t = TownOf(g, fierce);
                t.trips = 99f;
                Say(!cs.Buy(t) && cs.WhyNotSold(t).Contains("last"), "the fierce don't sell: " + cs.WhyNotSold(t));
            }
            catch (System.Exception) { fails++; throw; }
            finally { Tidy(); Debug.Log(RivalCheck + "ways: " + (fails == 0 ? "PASSED" : $"FAILED ({fails} wrong)")); }
        }

        /// Check: new cities, yours and theirs; building in one that was won; and all of it opened again.
        [MenuItem("Spork/Check New Cities")]
        public static void CheckNewCities()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log(RivalCheck + "cities: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var g = WithYard(3);
                var cs = g.civs;
                var f = g.fleet;
                g.hud.canvas.enabled = true;
                g.map.Open();
                g.Step(0.05f);
                g.map.Close();
                foreach (var c in cs.all) (c.force, c.shells) = (0f, 0f);
                var free = g.pretend.cities.Where(c => c.empty && c.isle != 0).ToList();
                Say(free.Count == 6 && g.pretend.cities.Count == 20, $"{free.Count} free places on the islands of the others, of 20 places in all");
                var place = free[0];
                var v = f.Add(g.data.modern.book[0], f.ways.On(g.world.islands[place.isle]).Snap(place.at + Vector3.back * 45f, 0), 0f, 0);
                g.Shells = 6000;
                cs.Settle(new List<Vehicle> { v }, place);
                Say(!cs.Busy(v), "not enough shells: " + g.hud.events.Last);
                g.Shells = 40000;
                cs.Settle(new List<Vehicle> { v }, place);
                Say(cs.Busy(v), g.hud.events.Last);
                float time = 0f;
                for (; time < 120f && place.empty; time += 0.1f) g.Step(0.1f);
                Say(!place.empty && place.owner == 0 && g.cities.Count == 2 && g.Shells <= 40000 - Civs.CityPrice + g.ShellsASecond() * (time + 1f), $"{time:0} s later it stands: " + g.hud.events.Last);
                g.LookAt(place.at, 50f);
                Pass(g, 0.5f);
                Say(g.Here == g.cities[1] && g.hud.bar != null, "looked at from near, the bar below is about it");
                g.Shells = 200000;
                var streets = g.Here.streets.all.Count;
                PullAll(g, 4);
                Say(g.Here.streets.all.Count > streets, $"streets can be pulled there ({g.Here.streets.all.Count - streets} more) " + string.Join(" / ", Enumerable.Range(0, 12).Select(i => { var s = g.Here.streets.Pull(Round(g, i * 30f, Streets.Square - 1f), Round(g, i * 30f + 8f, 30f)); return s == null ? "none" : g.Here.Wrong(s) ?? "fine"; }).Distinct()) + $" owner {g.Here.owner} {g.Here == g.cities[1]}");
                bool yard = PutSomewhere(g, CityKind.Yard), home = PutSomewhere(g, CityKind.Home) && PutSomewhere(g, CityKind.Home);
                Pass(g, 60f);
                Say(yard && home && g.Here.buildings.Exists(b => b.kind == CityKind.Yard) && f.Yard != null, "a yard and two homes, and the vehicles can be built there, too");

                // The others found one, too.
                var theirs = free.First(c => c.empty);
                var who = Peaceful(g);
                int events = g.towns.all.Count;
                cs.minds.founded(cs.minds.spots[theirs.index], who.id);
                Say(g.towns.all.Count == events + 1 && theirs.owner == who.id && cs.Cities(who.id) == 2, "somebody else founds one: " + g.hud.events.Last);
                g.map.Open();
                Pass(g, 0.2f, 0.05f);
                g.map.Close();

                // Building in one that was won.
                var won = TownOf(g, Peaceful(g, c => c != who));
                g.towns.Take(won, 0, Way.Trade);
                g.LookAt(won.At, 50f);
                Pass(g, 0.5f);
                Say(g.Here == won.city && g.Here.old == won.place, $"{won.Name} is yours now, and the bar is about it");
                int day = g.ShellsASecond(), stood = g.Here.buildings.Count;
                int put = 0;
                for (int i = 0; i < 3; i++) if (PutSomewhere(g, CityKind.Home)) put++;
                Say(g.Here.Snap(CityKind.Home, won.place.ways[0][4]).Item3 != null, "along the old streets there is no room left: " + g.tools.Words());
                foreach (var way in won.place.ways.ToList())
                {
                    Vector3 end = way[way.Length - 1], ahead = Flat2(end - way[way.Length - 3]).normalized;
                    foreach (float turn in new[] { 0f, 30f, -30f, 60f, -60f }) if (PullStreet(g, end, end + Quaternion.Euler(0f, turn, 0f) * ahead * 20f)) break;
                }
                Say(g.Here.streets.all.Count > g.Here.streets.given, $"{g.Here.streets.all.Count - g.Here.streets.given} new streets begin at the ends of the old ones");
                if (put == 0) { for (int i = 0; i < 3; i++) if (PutSomewhere(g, CityKind.Home)) put++; }
                if (put == 0) Debug.Log(RivalCheck + $"cities:   {g.Here.streets.all.Count} streets ({g.Here.streets.given} given): " + string.Join(" / ", g.Here.streets.all.SelectMany(s => s.way.Where((_, i) => i > 1 && i % 2 == 0).Select(p => g.Here.Snap(CityKind.Home, p + Vector3.Cross(Vector3.up, s.way[1] - s.way[0]).normalized * 5f).Item3 ?? "fine")).GroupBy(x => x).Select(x => x.Key + " x" + x.Count())));
                Pass(g, 60f);
                Say(put > 0 && g.Here.buildings.Count == stood + put, $"{put} new homes stand between the old houses");
                var clash = won.place.houses.Where(x => g.Here.buildings.Any(b => Flat(b.at, x) < b.Info.radius + x.y * 0f)).Count();
                Say(clash == 0, "none in an old house");
                float sum = 0f; int frames = 0;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (; frames < 120; frames++) g.Step(0.016f);
                sum = (float)watch.Elapsed.TotalMilliseconds / frames;
                Say(sum < 9f, $"a moment takes {sum:0.0} ms");

                // Opened again.
                AutoSave.On = true;
                g.Gather();
                AutoSave.On = false;
                var data = JsonUtility.FromJson<Spork.Gameplay.SaveData>(JsonUtility.ToJson(g.data));
                int homes = g.cities.Sum(c => c.Count(CityKind.Home));
                string called = place.called, wonName = won.Name;
                var owners = string.Join(",", g.pretend.cities.Select(c => c.empty ? -1 : c.owner));
                StageHandoff.StoreModern(data, true);
                g = StartStage<ModernWarGame>(ModernScenePath);
                Pass(g, 1f);
                Say(g.cities.Count == 3 && g.cities.Sum(c => c.Count(CityKind.Home)) == homes && string.Join(",", g.pretend.cities.Select(c => c.empty ? -1 : c.owner)) == owners && g.pretend.cities[place.index].called == called, "opened again: every city, house and owner is as it was");
                Say(g.cities.Exists(c => c.old != null) && g.towns.all.Exists(t => t.Name == wonName && t.Owner == 0), "the one that was won, too");
                g.LookAt(g.cities[1].at, 50f);
                Pass(g, 0.5f);
                Say(g.Here == g.cities[1], "and one can go on building there");
                g.EventKey();
            }
            catch (System.Exception) { fails++; throw; }
            finally { Tidy(); Debug.Log(RivalCheck + "cities: " + (fails == 0 ? "PASSED" : $"FAILED ({fails} wrong)")); }
        }

        /// Pictures of the others: a city's card, a feast, a fight between others, a city that was founded, and the map.
        public static void RenderRivalPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            try
            {
                var g = WithYard(5, 1);
                var h = WithHarbour(g);
                var cs = g.civs;
                var f = g.fleet;
                var sky = Object.FindAnyObjectByType<SkyLight>();
                void Shot(string name, Canvas canvas = null)
                {
                    if (canvas != null) UiKit.CaptureWith(canvas, g.cam);
                    if (sky != null) sky.Whole();
                    for (int i = 0; i < 5; i++) Render(g.cam, Path.Combine(outDir, "rivals-" + name + ".png"));
                }
                var mild = Peaceful(g, c => c.character == Character.Careful);
                var t = TownOf(g, mild);
                f.Add(g.data.modern.book[0], f.ways.On(t.isle).Snap(t.At + Vector3.back * 32f, 0), 20f, 0);
                g.LookAt(t.At, 62f);
                g.hud.canvas.enabled = true;
                t.trips = 3f;
                g.hud.card.Open(t);
                Pass(g, 1f);
                Shot("card", g.hud.canvas);
                g.Shells = 36000;
                cs.GiveFeast(t);
                g.hud.card.Close();
                g.LookAt(t.At + Vector3.back * 5f, 34f);
                Pass(g, 4f, 0.05f);
                foreach (var x in Object.FindObjectsByType<Feast>(FindObjectsSortMode.None)) for (int i = 0; i < 60; i++) x.Step(0.05f);
                Shot("feast", g.hud.canvas);
                var angry = cs.Of(cs.Lookout);
                g.hud.card.Open(TownOf(g, angry));
                g.LookAt(TownOf(g, angry).At, 62f);
                Pass(g, 1f);
                Shot("angry", g.hud.canvas);
                g.hud.card.Close();
                // Yours, new.
                var place = g.pretend.cities.First(c => c.empty && c.isle != 0);
                cs.FoundCity(place);
                g.LookAt(place.at, 50f);
                Pass(g, 1f);
                g.Shells = 200000;
                PullAll(g, 4);
                for (int i = 0; i < 4; i++) PutSomewhere(g, CityKind.Home);
                PutSomewhere(g, CityKind.Tower);
                Pass(g, 70f);
                Shot("founded", g.hud.canvas);
                // A fight of others.
                var victim = Peaceful(g, c => cs.all.Any(o => o.Hates(c.id)) && c != mild);
                var spot = TownOf(g, victim);
                var from = cs.all.First(o => o.Hates(victim.id));
                cs.minds.Force(from, TownOf(g, from).spot, spot.spot, 5f);
                var us = LandAt(g, spot, 3);
                victim.war = false;
                foreach (var v in us) v.at = f.ways.On(spot.isle).Snap(spot.At + Quaternion.Euler(0f, us.IndexOf(v) * 25f, 0f) * (Flat2(spot.Beach.land - spot.At).normalized * 38f), 0);
                Pass(g, 1f);
                var there = f.others.Find(v => v.side == from.id && Flat(v.at, spot.At) < 90f);
                if (there != null) f.Attack(us, there);
                Pass(g, 4f, 0.05f);
                g.LookAt(Vector3.Lerp(spot.At, us[0].at, 0.7f), 60f);
                Shot("help", g.hud.canvas);
                // Traders on the sea, seen from high up, and the map.
                var boat = f.Add(g.data.modern.boats[0], f.ways.Afloat(h.at), 0f, 0);
                cs.Come(new List<Vehicle> { boat }, t);
                Pass(g, 14f);
                g.LookAt(boat.at, 90f);
                Shot("trade", g.hud.canvas);
                g.map.Open();
                Pass(g, 0.3f, 0.05f);
                Shot("map", g.map.canvas);
                g.map.Close();
                Debug.Log("[Spork] rival pictures done");
            }
            finally { Tidy(); }
        }
    }
}

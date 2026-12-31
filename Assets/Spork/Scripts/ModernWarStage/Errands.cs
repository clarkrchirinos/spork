using System.Collections.Generic;
using System.Linq;
using Spork.UI;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// What vehicles and boats of yours do by themselves once they were sent: trade with a city, bring its people presents and music, or
    /// found a new city on a free place.
    public partial class Civs
    {
        public enum Kind { Trade, Visit, Found }
        public class Errand
        {
            public Kind kind;
            public Vehicle v;
            public Town town;
            public PretendWorld.City place;
            /// Trade: 0 on the way there, 1 there, 2 on the way home, 3 at home.
            public int stage;
            public float next, tries;
            public Vector3 home;
        }
        public readonly List<Errand> errands = new List<Errand>();

        public const int CityPrice = 10000, FeastPrice = 2000, BasketPrice = 100;
        /// How much of presents and of music counts on one day.
        public const float GiftsADay = 0.12f, SongsADay = 0.09f;
        const float Every = 5f, WarnTime = 7f;

        /// Has it something to do that nothing else may interrupt?
        public bool Busy(Vehicle v) => errands.Exists(e => e.v == v);
        public Errand Of(Vehicle v) => errands.Find(e => e.v == v);
        public void Forget(IEnumerable<Vehicle> who) { foreach (var v in who) { errands.RemoveAll(e => e.v == v); v.route = 0; } }
        static float Far(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        // ---------- A click with the right button ----------

        int warned;
        float warnedAt = -99f;

        /// They were sent to a city there is peace with. False: it means war, and they should attack.
        public bool Come(List<Vehicle> who, Town t)
        {
            var c = Of(t.Owner);
            if (c == null || c.war) return false;
            var traders = who.FindAll(v => v.Boat && v.n.carries > 0 && v.cargo.Count == 0);
            var kind = who.FindAll(v => v.n.Kind && !traders.Contains(v));
            if (traders.Count == 0 && kind.Count == 0)
            {
                if (warned == c.id && clock - warnedAt < WarnTime) { warned = 0; return false; }
                (warned, warnedAt) = (c.id, clock);
                game.hud.events.Add($"There is <b>peace</b> with the {c.Name}. Right click once more if you really want to begin a war. (A boat with a deck would trade with them; horns and baskets make friends.)", 12f, true);
                return true;
            }
            Forget(traders.Concat(kind));
            foreach (var v in traders) Trade(v, t, true);
            if (kind.Count > 0) Visit(kind, t);
            return true;
        }

        // ---------- Trade ----------

        void Trade(Vehicle v, Town t, bool tell)
        {
            Fleet.Stop(new List<Vehicle> { v });
            errands.Add(new Errand { kind = Kind.Trade, v = v, town = t, home = Fleet.Haven });
            v.route = t.place.index + 1;
            v.Send(Vehicle.Order.Go, Berth(t.Water, v));
            if (tell) game.hud.events.Add($"Your {v.design.name} trades with <b>{t.Name}</b> now. It goes to and fro by itself, and brings shells every time.", 12f);
        }

        /// (Two boats don't lie in the same spot.)
        Vector3 Berth(Vector3 at, Vehicle v) => Fleet.ways.Afloat(at + Quaternion.Euler(0f, Fleet.yours.IndexOf(v) * 137.5f, 0f) * Vector3.forward * 9f);

        /// What one trip brings: more from further off.
        public static int Brings(Town t, Vector3 home) => Mathf.RoundToInt(400f + 1.2f * Far(t.At, home));

        // (True: it is over.)
        bool Trading(Errand e, float dt)
        {
            var c = Of(e.town.Owner);
            if (c == null || c.war) return true;
            if (e.stage == 1 || e.stage == 3)
            {
                if ((e.next -= dt) > 0f) return false;
                e.stage = (e.stage + 1) % 4;
                e.v.Send(Vehicle.Order.Go, Berth(e.stage == 2 ? e.home : e.town.Water, e.v));
                return false;
            }
            var goal = e.stage == 0 ? e.town.Water : e.home;
            if (e.v.Moving) return false;
            if (Far(e.v.at, goal) > 24f) { e.v.Send(Vehicle.Order.Go, Berth(goal, e.v)); return (e.tries += 1f) > 8f; }
            e.tries = 0f;
            e.next = 6f;
            if (e.stage == 0) { e.stage = 1; return false; }
            e.stage = 3;
            int shells = Brings(e.town, e.home);
            game.Shells += shells;
            if (e.v.Boat) game.sounds.War(null, e.v.at, 0.3f, 4f, "Bell");
            c.shells += shells * 0.5f / CityMoney.Dearer;
            Did(Deed.Trade, c.id);
            float before = e.town.trips;
            e.town.trips += 1f;
            int need = Winning.Trips(c);
            bool last = c.character == Character.Fierce && Cities(c.id) == 1;
            if (before < need && e.town.trips >= need && !last) game.hud.events.Add($"<b>{e.town.Name}</b> trades so much with you that the {c.Name} would sell it, for {Winning.Price(e.town, c)} shells. Click on the city.", 22f, false, e.town.At);
            else game.hud.events.Add($"Your {e.v.design.name} is back from {e.town.Name} with {shells} shells.", 4f);
            return false;
        }

        // ---------- Presents and music ----------

        void Visit(List<Vehicle> who, Town t)
        {
            var land = who.FindAll(v => !v.Boat);
            if (land.Count > 0) Fleet.Send(land, Square(t));
            foreach (var v in who.Where(v => v.Boat)) v.Send(Vehicle.Order.Go, Berth(t.Water, v));
            foreach (var v in who) errands.Add(new Errand { kind = Kind.Visit, v = v, town = t });
            game.hud.events.Add($"On the way to <b>{t.Name}</b>, with " + (who.Exists(v => v.n.arm == Arm.Gifts) ? who.Exists(v => v.n.arm == Arm.Horn) ? "music and presents." : "presents." : "music."), 8f);
        }

        /// Where visitors stop: at the end of the houses, toward the sea.
        Vector3 Square(Town t)
        {
            var way = Vector3.ProjectOnPlane(t.Water - t.At, Vector3.up).normalized;
            return Fleet.ways.On(t.isle).Snap(t.At + way * 20f, 0);
        }

        bool Visiting(Errand e, float dt)
        {
            var v = e.v;
            var c = Of(e.town.Owner);
            if (c == null || c.war) return true;
            if (v.Moving || v.aboard != null || v.cross != null) return false;
            if (Far(v.at, v.Boat ? e.town.Water : e.town.At) > (v.Boat ? 30f : 48f)) { if (v.Boat) v.Send(Vehicle.Order.Go, Berth(e.town.Water, v)); else Fleet.Send(new List<Vehicle> { v }, Square(e.town)); return (e.tries += 1f) > 6f; }
            if (!v.Air) v.yaw = Mathf.MoveTowardsAngle(v.yaw, Quaternion.LookRotation(Vector3.ProjectOnPlane(e.town.At - v.at, Vector3.up)).eulerAngles.y, 60f * dt);
            if ((e.next -= dt) > 0f) return false;
            e.next = Every;
            bool gifts = v.n.arm == Arm.Gifts;
            if (gifts ? c.gifts >= GiftsADay : c.songs >= SongsADay)
            {
                game.hud.events.Add(gifts ? $"The {c.Name} have enough presents for today. Tomorrow they are glad about more." : $"The {c.Name} have heard enough music for today. Tomorrow they like to listen again.", 10f);
                return true;
            }
            if (gifts && game.Shells < BasketPrice) return true;
            if (gifts) game.Shells -= BasketPrice;
            Fleet.Please(v, Towns.HallOf(e.town));
            float before = c.Mood, times = Taste(c) * v.design.In(PartSlot.Weapon).size * 0.8f, much = Civ.InfoOf(Deed.Gifts).each * times;
            if (gifts) c.gifts += much; else c.songs += much;
            Did(gifts ? Deed.Gifts : Deed.Songs, c.id, times);
            Mood(c, before);
            return false;
        }

        void Mood(Civ c, float before)
        {
            int was = Civ.MoodOf(before);
            if (c.Face > was && c.Face < 5) game.hud.events.Add($"The {c.Name} are {(c.Face == 1 ? "a little less angry now" : c.Face == 2 ? "not angry any more" : c.Face == 3 ? "<b>friendly</b> to you now" : "<b>fond of you</b> now")}.", 10f);
        }

        /// Why there can be no feast on their square just now; null: there can.
        public string WhyNoFeast(Town t)
        {
            var c = Of(t.Owner);
            if (c.war) return "You are at war.";
            if (c.feasted) return "They had a feast today already.";
            if (!Fleet.yours.Exists(v => v.aboard == null && (v.Boat ? Far(v.at, t.Water) < 60f : Far(v.at, t.At) < 60f))) return "First send somebody there who brings the food.";
            return game.Shells < FeastPrice ? $"You need {FeastPrice - Mathf.FloorToInt(game.Shells)} more shells." : null;
        }

        public bool GiveFeast(Town t)
        {
            if (WhyNoFeast(t) != null) return false;
            var c = Of(t.Owner);
            game.Shells -= FeastPrice;
            float before = c.Mood;
            c.feasted = true;
            Did(Deed.Feast, c.id, Taste(c));
            Feast.Hold(game, t, c.creature.design);
            game.hud.events.Add($"A feast in <b>{t.Name}</b>! Everybody eats, sings and dances.", 10f, false, t.At);
            Mood(c, before);
            return true;
        }

        // ---------- A new city ----------

        /// A free place near there; null: none.
        public PretendWorld.City FreeAt(Vector3 p, float within = 26f) => game.pretend.cities.Find(c => c.empty && !c.lookout && Far(c.at, p) < within);

        /// Sends somebody to found a city there.
        public void Settle(List<Vehicle> who, PretendWorld.City place)
        {
            if (game.Shells < CityPrice) { game.hud.events.Add($"A new city costs {CityPrice} shells. You need {CityPrice - Mathf.FloorToInt(game.Shells)} more.", 8f, true); return; }
            Forget(who);
            Fleet.Send(who, place.at);
            errands.Add(new Errand { kind = Kind.Found, v = who[0], place = place });
            game.hud.events.Add($"Settlers are on the way. When they arrive they found a new city, for {CityPrice} shells.", 10f);
        }

        bool Founding(Errand e)
        {
            if (!e.place.empty || e.place.lookout) { game.hud.events.Add("Somebody else was faster: the place isn't free any more.", 10f, true); return true; }
            if (e.v.aboard != null || e.v.cross != null || e.v.Moving) return false;
            if (Far(e.v.at, e.v.Boat ? Fleet.ways.Afloat(e.place.at) : Fleet.ways.At(e.v.at).Snap(e.place.at, e.v.n.Grade)) > 20f) return (e.tries += 1f) > 60f;
            if (game.Shells < CityPrice) { game.hud.events.Add($"The settlers are there, but a new city costs {CityPrice} shells.", 10f, true); return true; }
            game.Shells -= CityPrice;
            FoundCity(e.place);
            return true;
        }

        public Town FoundCity(PretendWorld.City place)
        {
            var isle = game.world.islands[place.isle];
            var c = City.Make(game.world, new City.Save { name = place.called, isle = place.isle, at = place.at - isle.at }, game.Colour, null, false);
            c.place = place;
            // (Its hall is built as your book says.)
            if (c.Hall != null && game.data.modern.House(CityKind.Hall)?.Chosen is HouseDesign d) c.Again(c.Hall, d, 1f);
            game.cities.Add(c);
            game.Watch(c);
            game.pretend.Found(place, 0, true, 1f);
            place.flag.position = c.FlagAt;
            var t = Towns.Add(place);
            Bind(t, minds.spots[place.index]);
            (t.spot.owner, t.spot.since) = (0, 0f);
            c.changed = true;
            pennants.Lay();
            game.sounds.War("Won", place.at, 0.6f, 1f);
            game.sounds.War(null, place.at, 0.5f, 1f, "FlagUp");
            game.sounds.War("Cheer", place.at, 0.5f, 1f);
            game.hud.events.Add($"<b>{place.called}</b> is founded: your new city! Look at it, and build streets and houses as at home.", 24f, false, place.at);
            game.autoSave.Soon();
            return t;
        }

        // ---------- Every moment ----------

        void Errands(float dt)
        {
            if (M.today != M.days) { M.today = M.days; foreach (var c in all) (c.gifts, c.songs, c.feasted) = (0f, 0f, false); }
            foreach (var e in errands.ToList())
            {
                if (!e.v.Alive) { errands.Remove(e); continue; }
                bool over = e.kind == Kind.Trade ? Trading(e, dt) : e.kind == Kind.Visit ? Visiting(e, dt) : Founding(e);
                if (!over) continue;
                errands.Remove(e);
                e.v.route = 0;
            }
        }

        public string Words(Errand e) => e.kind == Kind.Trade ? $"trades with {e.town.Name}" : e.kind == Kind.Visit ? $"visits {e.town.Name}" : "founds a new city";
    }
}

using System.Linq;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// The golden line at the top: what there is to do, one thing at a time and never two together, how much of it is done, and a
    /// golden mark over the place. How far you are is saved and never goes back; what was done already is passed over.
    public class ModernGoals
    {
        public enum Goal { City, Water, First, Air, Power, Half, Whole, Ship, Over }
        public const int Homes = 3, Shops = 2, Vehicles = 2, Cities = 4;
        /// How long "Well done!" stays, and the very last line.
        public const float Cheer = 2.6f, LastFor = 30f;
        /// From this near the view looks at an island, not at the sea.
        public const float Near = 280f;

        readonly ModernWarGame game;
        readonly Transform marker;
        float clock, next, cheer, over;
        ModernSave M => game.data.modern;

        public Goal At => (Goal)M.step;
        public string Text { get; private set; } = "";
        /// The smaller line under it: just what is to be done now.
        public string Way { get; private set; } = "";
        public Vector3? Where { get; private set; }
        public bool Danger { get; private set; }
        public bool Cheering => cheer > 0f;
        public bool Marked => marker.gameObject.activeSelf;

        public ModernGoals(ModernWarGame g)
        {
            game = g;
            marker = LandGoals.Marker(g.transform);
            marker.name = "golden mark";
            // (A game from before there were goals, or one that has done more than it was asked for.)
            while (M.step < (int)Goal.Over && Done(At)) M.step++;
            if (At == Goal.Over) over = LastFor;
        }

        int Many(CityKind k) => game.cities.Where(c => c.owner == 0).Sum(c => c.Count(k, true));
        int Begun(CityKind k) => game.cities.Where(c => c.owner == 0).Sum(c => c.Count(k));
        int Built(int kind) => game.fleet.yours.Count(v => v.Alive && v.design.kind == kind);
        int Held => game.towns.Held.Count();
        int All => game.towns.all.Count;

        bool Done(Goal s) => s switch
        {
            Goal.City => Many(CityKind.Home) >= Homes && Many(CityKind.Workshop) >= Shops && Built(0) >= Vehicles,
            Goal.Water => Many(CityKind.Harbour) > 0 && Built(1) > 0 && M.looked,
            Goal.First => Held >= 2,
            Goal.Air => Many(CityKind.Airfield) > 0 && Built(2) > 0,
            Goal.Power => Held >= Cities,
            Goal.Half => Held * 2 >= All,
            Goal.Whole => Held == All,
            Goal.Ship => M.ended,
            _ => false,
        };

        /// What it is called, what to do for it just now, and where.
        (string words, string way, Vector3? place) Now()
        {
            string Of(int have, int want) => $"{have} of {want}";
            string Put(CityKind k, int want, string many)
            {
                int have = Many(k), on = Begun(k) - have;
                return have + on >= want ? $"{many}: {Of(have, want)}. The rest is being built." : $"Put down {many.ToLowerInvariant()}: {Of(have, want)}";
            }
            string Make(int kind, string what, string tab) => game.fleet.jobs.Exists(j => j.design.kind == kind) ? $"Your {what} is being built" : M.Book(kind).TrueForAll(d => d.Missing() != null) ? $"Press Vehicles, then {tab}, and design {(kind == 2 ? "an" : "a")} {what}" : $"Press Vehicles, then {tab}, and build {(kind == 2 ? "an" : "a")} {what}";
            switch (At)
            {
                case Goal.City:
                {
                    string way = Many(CityKind.Home) < Homes ? Put(CityKind.Home, Homes, "Homes") : Many(CityKind.Workshop) < Shops ? Put(CityKind.Workshop, Shops, "Workshops")
                        : Built(0) >= Vehicles ? "" : Many(CityKind.Yard) == 0 ? Begun(CityKind.Yard) > 0 ? "Your vehicle yard is being built" : "Put down a vehicle yard"
                        : game.fleet.jobs.Exists(j => j.design.kind == 0) ? "Your vehicle is being built" : $"Press Vehicles, and build one: {Of(Built(0), Vehicles)}";
                    return ("A working city", way, null);
                }
                case Goal.Water:
                    if (Many(CityKind.Harbour) == 0) return Begun(CityKind.Harbour) > 0 ? ("Across the water", "Your harbor is being built", null) : ("Across the water", "Pull a street to the shore, and put a harbor there", Shore());
                    if (Built(1) == 0) return ("Across the water", Make(1, "boat", "Boats"), null);
                    return ("Across the water", "Look at another island: press M, and click on one", Other());
                case Goal.First: { var (way, at) = Next(); return ("Win your first city", way, at); }
                case Goal.Air:
                    if (Many(CityKind.Airfield) == 0) return ("In the air", Begun(CityKind.Airfield) > 0 ? "Your airfield is being built" : Away ? "Go home with H, and put down an airfield" : "Put down an airfield, on level ground", null);
                    return ("In the air", Make(2, "aircraft", "In the air"), null);
                case Goal.Power: { var (way, at) = Next(); return ($"Four cities: {Of(Held, Cities)}", way, at); }
                case Goal.Half: { var (way, at) = Next(); return ($"Half the sea: {Of(Held, (All + 1) / 2)} cities", way, at); }
                case Goal.Whole: { var (way, at) = Next(); return ($"The whole sea: {Of(Held, All)} cities", way, at); }
                case Goal.Ship: { var (way, at) = ToTheStars(); return ("The great ship", way, at); }
                default: return over < LastFor ? ("The whole sea is yours!", "And your ship flies to the stars", null) : ("", "", null);
            }
        }

        (string way, Vector3? at) ToTheStars()
        {
            var y = game.yard;
            if (y == null)
            {
                if (Shipyard.Harbour(game).harbour != null) return ("Your peoples look for a good place by the harbor", null);
                return Begun(CityKind.Harbour) > 0 ? ("Your harbor is being built", null) : ("Pull a street to the shore, and put a harbor there", Shore());
            }
            var at = y.transform.position;
            if (!y.Gathered) return ($"Each people brings a piece of it: {y.Here} of {DesignParts.Brought.Length}", at);
            if (!M.designed) return ("All pieces are here. Put your ship together", at);
            return M.built < 1f ? ("Your ship is being built", at) : ("Your ship is ready for its first flight", at);
        }

        /// Are you looking at something else than your first city, where there is most room?
        bool Away => game.city.owner == 0 && Vector3.ProjectOnPlane(game.city.at - game.view.focus, Vector3.up).sqrMagnitude > 130f * 130f;

        Vector3 Shore()
        {
            var c = game.city;
            return c.isle.coast.OrderBy(p => (p - c.at).sqrMagnitude).First();
        }

        Vector3? Other() => game.towns.all.Where(t => t.isle != game.world.Yours).OrderBy(t => (t.At - game.Home).sqrMagnitude).Select(t => (Vector3?)t.At).FirstOrDefault();

        /// The city that can be had most easily, and what has to be done for it.
        (string way, Vector3? at) Next()
        {
            var civs = game.civs;
            var ready = civs.all.Find(civs.WouldJoin);
            if (ready != null) { var t = game.towns.NearestOf(ready.id, game.Home); return ($"The {ready.Name} want to join you: click on {t.Name}", t.At); }
            var sold = game.towns.all.Find(t => civs.Of(t.Owner) != null && civs.WhyNotSold(t) == null);
            if (sold != null) return ($"You can buy {sold.Name} now: click on it", sold.At);
            // (The ones you are at war with first: those are begun. Then the weakest, and that is the nearest.)
            var easy = game.towns.all.Where(t => t.Owner != 0 && civs.Of(t.Owner) != null).OrderBy(t => t.rank - (civs.War(t.Owner) ? 2.5f : 0f) - 3f * Winning.Fought(t)).FirstOrDefault();
            if (easy == null) { var lost = game.towns.all.Find(t => t.Owner != 0); return lost == null ? ("", null) : ($"Win {lost.Name} back", lost.At); }
            if (easy.First) return ("Win your first city back", easy.At);
            if (civs.Band.Count > 0) return ($"The last ones hold together. Win {easy.Name}, and all give up", easy.At);
            return At == Goal.First ? ($"Click on {easy.Name}, and see the three ways to win it", easy.At) : ($"The easiest now: {easy.Name}, of the {civs.Of(easy.Owner).Name}", easy.At);
        }

        /// A city of yours that somebody attacks.
        Town Attacked()
        {
            foreach (var t in game.towns.Held)
                if (t.alarm > 0f && game.fleet.others.Exists(v => v.Alive && v.Team != 0 && !v.calm && !game.raids.guards.Contains(v) && (v.at - t.At).sqrMagnitude < Towns.Alarm * Towns.Alarm)) return t;
            return null;
        }

        /// hidden: something else is on the screen now.
        public void Step(float dt, bool hidden)
        {
            clock += dt;
            // (Looked at from near by, in any way.)
            if (!M.looked && game.view.distance < Near && game.world.At(game.view.focus.x, game.view.focus.z) is IslandCopy i && i != game.world.Yours && (i.at - game.view.focus).magnitude < Island.Extent * 0.8f) M.looked = true;
            if (hidden) { (Text, Way, Where, Danger) = ("", "", null, false); next = 0f; }
            else
            {
                if (At == Goal.Over) over += dt;
                if (cheer > 0f && (cheer -= dt) <= 0f) next = 0f;
                if (cheer <= 0f && (next -= dt) <= 0f)
                {
                    next = 0.4f;
                    var bad = Attacked();
                    if (bad != null) (Text, Way, Where, Danger) = ($"{(bad.First ? "Your city" : bad.Name)} is attacked!", "Send your vehicles there", bad.At, true);
                    else if (Done(At))
                    {
                        M.step++;
                        cheer = Cheer;
                        (Text, Way, Where, Danger) = ("Well done!", "", null, false);
                        game.sounds.War("Won", game.cam.transform.position, 0.3f, 2f);
                        game.autoSave.Soon();
                    }
                    else { (Text, Way, Where) = Now(); Danger = false; }
                }
            }
            bool shows = Where.HasValue;
            if (marker.gameObject.activeSelf != shows) marker.gameObject.SetActive(shows);
            if (!shows) return;
            var p = Where.Value;
            // (Over the roofs and flags of a city.)
            LandGoals.Hover(marker, new Vector3(p.x, game.world.Top(p.x, p.z) + (At == Goal.Water && Many(CityKind.Harbour) == 0 && !Danger ? 1f : 14f), p.z), game.cam.transform.position, clock);
            // (From high up it is as large as from near by.)
            marker.localScale *= Mathf.Max(1f, game.view.distance / 170f);
        }
    }
}

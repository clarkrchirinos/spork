using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Spork.ModernWarStage
{
    /// So that the end never drags: when only the last few cities aren't yours, those who like you join you, and the others band
    /// together. Win one city of theirs, in any way, and all of them give up.
    public partial class Civs
    {
        /// From this many cities on that are not yours.
        public const int LastFew = 3;

        /// The peoples that hold together against you (none: nobody yet, or it is over).
        public List<Civ> Band => M.band == 1 ? all.FindAll(c => Cities(c.id) > 0) : none;
        static readonly List<Civ> none = new List<Civ>();
        /// One of theirs was won: they give up as soon as nothing else happens.
        bool giveUp;

        static string Named(IEnumerable<string> names)
        {
            var n = names.ToList();
            return n.Count == 1 ? n[0] : string.Join(", ", n.Take(n.Count - 1)) + " and " + n[n.Count - 1];
        }

        /// A city of theirs is yours now.
        void Falls(int was)
        {
            if (M.band == 1 && Of(was) != null) giveUp = true;
        }

        void LastOnes()
        {
            minds.resting = M.band > 0;
            if (giveUp)
            {
                giveUp = false;
                M.band = 2;
                var rest = all.FindAll(c => Cities(c.id) > 0);
                if (rest.Count == 0) return;
                game.hud.events.Add($"The {Named(rest.Select(c => c.Name))} <b>give up</b>. They lay down their weapons and join you, too.", 26f);
                foreach (var c in rest) JoinAll(c);
                return;
            }
            if (M.band != 0) return;
            var others = Towns.all.FindAll(t => t.Owner != 0);
            if (others.Count == 0 || others.Count > LastFew || Towns.Held.Count() < ModernGoals.Cities || others.Exists(t => Towns.Fighting(t) || t.First)) return;
            var left = all.FindAll(c => Cities(c.id) > 0);
            var kind = left.FindAll(c => !c.war && c.Mood >= 0f);

            var band = left.FindAll(c => !kind.Contains(c));
            M.band = band.Count == 0 ? 2 : 1;
            minds.resting = true;
            minds.plans.RemoveAll(p => !p.real);
            if (kind.Count > 0)
            {
                game.hud.events.Add($"Almost the whole sea is yours. The {Named(kind.Select(c => c.Name))} don't want to be left alone, and <b>join you</b>!", 26f);
                foreach (var c in kind) JoinAll(c);
                giveUp = false;
            }
            if (band.Count == 0) { game.autoSave.Soon(); return; }
            foreach (var c in band) foreach (var o in band) if (o != c) c.feeling[o.id] = 1f;
            string who = $"The {Named(band.Select(c => c.Name))}";
            game.hud.events.Add(band.Count == 1 && Cities(band[0].id) == 1 ? $"{who} are the last ones. Only their city is missing now." : band.Count == 1 ? $"{who} are the last ones. Win <b>one</b> city of theirs, in any way, and they give up." : $"{who} have <b>banded together</b> against you. Win <b>one</b> of their cities, in any way, and all of them give up.",
                40f, true, Towns.NearestOf(band[0].id, game.Home).At);
            game.sounds.War("Horn", game.cam.transform.position, 0.3f, 1f);
            game.autoSave.Soon();
        }

        /// All cities of theirs are yours, too, and there is a feast.
        void JoinAll(Civ c)
        {
            var theirs = Towns.all.Where(t => t.Owner == c.id).ToList();
            foreach (var t in theirs) Towns.Take(t, 0, Way.Friendship);
            Feast.Hold(game, theirs[0], c.creature.design);
        }
    }
}

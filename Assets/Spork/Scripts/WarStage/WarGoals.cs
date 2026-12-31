using System.Linq;
using Spork.Cell;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// One clear thing to do at a time, under the strip at the top: what, how far away and which way, with a golden marker over the
    /// place. It follows from how things stand, so nothing of it is saved; and it only shows the way: you may do anything else.
    public class WarGoals
    {
        public const float Look = 0.25f, MarkerNear = 7f, TownNear = 60f, FlagNear = 90f;

        readonly WarStageGame game;
        public string Text { get; private set; } = "";
        /// How far and which way ("120 m, to your left").
        public string Way { get; private set; } = "";
        public Vector3? Where { get; private set; }
        /// Somebody attacks you, or your friends.
        public bool Danger { get; private set; }
        public readonly Transform marker;
        float look, clock;
        Camp next;

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        float Off(Vector3 p) => Flat(p - game.player.transform.position).magnitude;

        public WarGoals(WarStageGame g)
        {
            game = g;
            marker = LandGoals.Marker(g.transform);
        }

        /// The nearest camp that isn't yours (it doesn't jump to another one that is hardly nearer).
        Camp Nearest()
        {
            next = game.camps.all.Where(c => !c.taken).OrderBy(c => Off(c.at) * (c == next ? 0.75f : 1f)).FirstOrDefault();
            return next;
        }

        /// Where to sail: the first island whose town isn't settled yet, the easiest first.
        int? Isle()
        {
            var war = game.data.war;
            for (int i = 0; i < Isles.Many; i++) if (i != war.at && war.TownOf(i).state == 0) return i;
            return null;
        }

        /// What there is to do now, and where. (No place: only the words. No words: nothing.)
        public (string words, Vector3? at, bool danger) Now()
        {
            var camps = game.camps;
            var town = camps.town;
            var war = game.data.war;
            if (camps.landing != null && (camps.landing.On || camps.landing.Soon)) { var (w, p) = camps.landing.Goal; return (w, p, true); }
            if (town?.raid != null) return ($"Beat the raiders, and save the {town.Name}", town.RaidAt, true);
            if (town != null && town.GivesUp) return ("Raise your flag in their town", town.post.flagAt, false);
            var empty = camps.all.Where(c => !c.taken && c.Empty && Off(c.flagAt) < FlagNear).OrderBy(c => Off(c.flagAt)).FirstOrDefault();
            if (empty != null) return ("Raise your flag in the camp", empty.flagAt, false);
            if (town == null || town.save.state != 0)
            {
                // (At home it ends by itself when everything is settled.)
                if (war.AllSettled) return game.Overseas ? ("Sail home: the war is over", game.boat.beach, false) : ("", null, false);
                return Isle() is int k ? (k == 0 ? "Sail home, and settle things with your neighbours" : $"Sail to the island of the {war.isles[k - 1].tribe.name}", game.boat.beach, false) : ("", null, false);
            }
            // (Word from home; not in the middle of a fight.)
            if (Landing.Calls(war, war.at) && !camps.Fighting) return ($"Sail home: the {town.Name} are on their way to your village!", game.boat.beach, true);
            // (Enough shells: that is the shortest way.)
            if (town.Affordable && !camps.Fighting) return ($"Give the chief of the {town.Name} your shells ({town.Left}), and they trust you", town.at, false);
            string count = $"  ({camps.Taken} of {camps.all.Count})";
            bool at = Off(town.at) < TownNear;
            var camp = Nearest();
            if (town.Foes || town.hostile || town.save.wrongs > 1)
            {
                // Every camp you take makes the town weaker.
                if (camp != null && !at && !town.post.Fighting) return ("Take their camps: that makes the town weaker" + count, camp.at, false);
                return ($"Beat the town of the {town.Name}", town.at, false);
            }
            if (town.ToDo is string todo && todo != "") return (todo, town.Place, false);
            // (The first camp shows you how to fight; then you meet them.)
            if (camps.Taken == 0 && camp != null && !at) return ("Take a camp" + count, camp.at, false);
            return ($"Meet the {town.Name}: put your gun away ({(game.player.gunAway ? "done" : "H")}), and talk to their chief", town.at, false);
        }

        /// In the middle of a fight for a camp or town: how many are still against you (0: there is no such fight).
        int Left(Vector3 at)
        {
            var town = game.camps.town;
            var c = game.camps.all.Find(k => !k.taken && k.Fighting && Off(k.at) < TownNear && Flat(k.at - at).magnitude < 1f) ?? (town != null && town.hostile && town.post.Fighting && Off(town.at) < TownNear && Flat(town.at - at).magnitude < 1f ? town.post : null);
            return c == null ? 0 : c.Seen + (c == town?.post && town.FriendsHere ? town.friends.Up : 0);
        }

        public void Step(float dt, bool hidden)
        {
            clock += dt;
            look -= dt;
            if (look <= 0f || hidden)
            {
                look = Look;
                (Text, Where, Danger) = hidden ? ("", null, false) : Now();
                Way = Where is not Vector3 w ? "" : Left(w) is int n && n > 0 ? $"{n} of them left" : LandGoals.Tell(game.player.transform.position, w, game.player.Look * Vector3.forward);
            }
            bool on = Where.HasValue && Off(Where.Value) > MarkerNear;
            if (marker.gameObject.activeSelf != on) marker.gameObject.SetActive(on);
            if (on) LandGoals.Hover(marker, Where.Value, game.cam.transform.position, clock);
        }
    }
}

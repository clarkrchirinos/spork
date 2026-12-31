using System.Collections.Generic;
using System.Linq;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// The two tribes that love guns stand by each other: attack the town of one, and some of the other come to help it.
    public partial class Town
    {
        /// After so long a fight they come; so many; and how long they go on looking when nobody of the town fights any more.
        public const float FriendsAfter = 7f, FriendsLook = 8f;
        public const int FriendsMost = 3;

        /// Those who would come (made at the start and out of sight until then; null: they have no friends), and whether they are here.
        public Camp friends;
        public bool FriendsHere { get; private set; }
        /// Whose town would send them (0: nobody's).
        public int FriendKind => kind switch { Kin.Guns => Kin.Best, Kin.Best => Kin.Guns, _ => 0 };
        /// Places at the edge from where one can walk into the town, and how long that way is.
        readonly List<(Vector3 at, float far)> waysIn = new List<(Vector3, float)>();
        bool came, leaving;
        float fought, quiet;

        void MakeFriends()
        {
            if (FriendKind == 0 || save.state != 0 || game.data.war.TownOf(FriendKind).state != 0) return;
            var way = new List<Vector3>();
            for (int i = 0; i < 24; i++)
            {
                var off = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
                var p = game.Ground(at + off * (RaidFrom - i % 3 * 6f));
                if (!game.finder.Stands(p) || !game.finder.Find(p, at + off * 4f, way)) continue;
                float far = 0f;
                var was = p;
                foreach (var w in way) { far += Flat(w - was).magnitude; was = w; }
                waysIn.Add((p, far));
            }
            if (waysIn.Count == 0) return;
            var theirs = game.data.war.TownOf(FriendKind);
            friends = new Camp { camps = camps, side = Side.Town, from = FriendKind, index = 8, at = at, looks = theirs.tribe.design, style = Mathf.Clamp(theirs.tribe.hut, 0, 3), colour = TribeColours.All[Mathf.Clamp(theirs.colour, 0, TribeColours.All.Length - 1)], leash = 95f, helping = true, fights = (Fighter)FriendKind, gifts = new string[0] };
            friends.root = new GameObject("friends").transform;
            friends.root.SetParent(game.transform, false);
            for (int k = 0; k < FriendsMost; k++) camps.Settle(friends, Guns[FriendKind][1 + k % (Guns[FriendKind].Length - 1)], waysIn[0].at, false);
            friends.root.gameObject.SetActive(false);
        }

        /// The ones who still can, for the mark at the top of the screen.
        public Vector3 FriendsAt
        {
            get
            {
                var up = friends.soldiers.Where(s => s.Able).ToList();
                return up.Count == 0 ? at : up.Aggregate(Vector3.zero, (a, s) => a + s.at) / up.Count;
            }
        }

        void FriendsCome()
        {
            came = FriendsHere = true;
            leaving = false;
            quiet = 0f;
            // Not out of thin air before your eyes, and not right beside you.
            var p = game.player;
            float Good((Vector3 at, float far) w)
            {
                float off = Flat(w.at - p.transform.position).magnitude;
                bool seen = Vector3.Dot((w.at - p.Eye).normalized, p.Look * Vector3.forward) > 0.4f && Soldier.Clear(game, p.Eye, w.at + Vector3.up * 1.4f);
                return Mathf.Min(off, 60f) * 0.4f - (off < 28f ? 60f : 0f) - (seen ? 40f : 0f) - Mathf.Max(0f, w.far - 60f) * 0.5f;
            }
            var from = waysIn.OrderByDescending(Good).First().at;
            friends.root.gameObject.SetActive(true);
            for (int k = 0; k < friends.soldiers.Count; k++)
            {
                var s = friends.soldiers[k];
                var place = game.Ground(from + Quaternion.Euler(0f, k * 120f, 0f) * Vector3.forward * 1.5f);
                if (!game.finder.Stands(place) && !game.finder.Snap(place, 6f, out place)) place = from;
                s.home = place;
                s.Again();
                s.PutAt(place, Quaternion.LookRotation(Flat(at - place)).eulerAngles.y);
                s.Alarm(p.transform.position, true);
            }
            camps.News($"The {game.data.war.TownOf(FriendKind).tribe.name} have come to help the {Name}!", true);
        }

        void FriendsGo()
        {
            if (friends == null) return;
            FriendsHere = false;
            friends.root.gameObject.SetActive(false);
        }

        void StepFriends(float dt)
        {
            if (friends == null) return;
            var you = game.player.transform.position;
            if (!FriendsHere)
            {
                if (save.state != 0 || came) return;
                fought = post.Fighting ? fought + dt : Mathf.Max(0f, fought - dt * 0.5f);
                if (fought > FriendsAfter && !post.Empty) FriendsCome();
                return;
            }
            friends.Step(dt, you);
            if (!friends.soldiers.Exists(s => s.gameObject.activeSelf)) { FriendsGo(); return; }
            if (post.Empty || save.state != 0)
            {
                // The town is lost: whoever is left runs back to their boat.
                if (leaving) return;
                leaving = true;
                if (!friends.Empty) camps.News($"The {game.data.war.TownOf(FriendKind).tribe.name} run away!");
                foreach (var s in friends.soldiers) if (s.Able) s.RunHome();
                return;
            }
            quiet = post.Fighting || friends.soldiers.Exists(s => s.Fighting && s.unseen < 1f) ? 0f : quiet + dt;
            foreach (var s in friends.soldiers)
            {
                if (!s.Able) continue;
                if (quiet > FriendsLook) { if (s.Fighting) s.Rest(); }
                // (They go on until they see somebody.)
                else if (s.unseen > 2.5f || s.mood < Soldier.Mood.Fight) s.March(post.Fighting ? you : at);
            }
            // You have gone: they come again another time, if there are any left.
            if (Away > 125f && !post.Fighting) { came = friends.Empty; fought = 0f; FriendsGo(); }
        }
    }
}

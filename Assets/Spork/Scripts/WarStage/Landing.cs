using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// The war comes to you: once you have taken a camp of one of the two tribes that love guns, they come over the sea to win it
    /// back. Two rafts land near your village, and they run to your flag to pull it down. Beat them, or stand by your flag.
    public class Landing
    {
        public enum Stage { Waiting, Sailing, Ashore, Leaving, Over }

        /// How long you have been at home in peace before they come, and how near your village; how long they sail, and from how
        /// far out; how long it takes them to pull down your flag, and from how near; how near you keep it up.
        public const float CalmFor = 20f, NearHome = 60f, SailFor = 21f, FarOut = 82f, WadeFor = 1.9f, PullFor = 25f, PullFar = 6.5f, StandBy = 5.5f;
        /// They come at most so often. (Beaten, they never come again.) And you hear of it on their island once you have so many of
        /// their camps: then they are nearly there when you get home.
        public const int MostTimes = 2, CalledAfter = 2;
        public const float SoonFor = 7f;
        /// Who comes: the big guns, and the best ones.
        static readonly GunType[][] Guns =
        {
            new[] { GunType.Shotgun, GunType.Shotgun, GunType.Sniper, GunType.Shotgun, GunType.Shotgun },
            new[] { GunType.Fast, GunType.Pistol, GunType.Shotgun, GunType.Pistol, GunType.Fast },
        };

        class Ship { public Transform raft; public Vector3 beach, dock, away; public readonly List<Soldier> crew = new List<Soldier>(); }

        readonly Camps camps;
        readonly WarStageGame game;
        /// Your village's flag on its pole: how far it is up is Camp.raised (below a half it is theirs).
        public readonly Camp flag;
        /// Those who come (made at the start, and out of sight until then; null: nobody would), and from which island.
        public Camp crew { get; private set; }
        public int from { get; private set; }
        readonly List<Ship> ships = new List<Ship>();
        public Stage stage { get; private set; }
        public float t { get; private set; }
        /// Only to look at: nothing changes and nothing is saved.
        bool trial;
        float calm, clock, won;
        bool told, half;

        /// They are on their way, or here.
        public bool On => stage == Stage.Sailing || stage == Stage.Ashore;
        public bool Ashore => stage == Stage.Ashore;
        /// You know that they are coming, and they aren't in sight yet.
        public bool Soon => stage == Stage.Waiting && crew != null && Calls(game.data.war, from);
        /// Your people are in their huts.
        public bool Danger => stage == Stage.Ashore || stage == Stage.Sailing && t > SailFor * 0.4f;
        /// They stand by your flag, and you don't.
        public bool Pulled { get; private set; }
        /// How far your flag is down (0 to 1).
        public float Down => 1f - flag.raised;
        public bool Cheering => stage == Stage.Leaving && won > 0f && t < 7f;
        public string Name => from > 0 ? game.data.war.isles[from - 1].tribe.name : "";
        public IReadOnlyList<Transform> Rafts => ships.Select(s => s.raft).ToList();
        public IReadOnlyList<Vector3> Beaches => ships.Select(s => s.beach).ToList();

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        Vector3 You => game.player.transform.position;

        public Landing(Camps c)
        {
            camps = c;
            game = c.game;
            flag = new Camp { camps = c, side = Side.Yours, index = 6, taken = true, raised = 1f, colour = game.RaiderColour, looks = game.data.creature, gifts = new string[0] };
            flag.root = new GameObject("village flag").transform;
            flag.root.SetParent(game.transform, false);
            flag.at = Pole();
            c.Flag(flag, flag.at);
            flag.Wave(0f);
            if (Next is int k) Make(k);
            if (from > 0 && game.data.war.sailing && Calls(game.data.war, from)) calm = CalmFor - SoonFor;
        }

        static bool Comes(WarSave war, int k)
        {
            if (k < 2) return false;
            var isle = war.isles[k - 1];
            return isle.camps.Count > 0 && !isle.repelled && isle.came < MostTimes && (isle.town == null || isle.town.state == 0);
        }

        /// Word from home while you are on this island: their boats are on the way to your village.
        public static bool Calls(WarSave war, int k) => Comes(war, k) && war.isles[k - 1].camps.Count >= CalledAfter && war.isles[k - 1].came == 0;

        /// Whose turn it is: those who lost a camp to you, and whose town still stands.
        int? Next
        {
            get
            {
                var war = game.data.war;
                for (int k = 2; k < Isles.Many; k++) if (Calls(war, k)) return k;
                for (int k = 2; k < Isles.Many; k++) if (Comes(war, k)) return k;
                return null;
            }
        }

        /// By the fire, where it is in nobody's way, and not before the targets.
        Vector3 Pole()
        {
            var best = game.Ground(game.fireAt + Vector3.forward * 5f);
            float least = float.MaxValue;
            for (float r = 4.2f; r < 13f; r += 0.8f)
                for (int i = 0; i < 24; i++)
                {
                    var p = game.Ground(game.fireAt + Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward * r);
                    if (!game.Free(p, 1f) || !game.finder.Stands(p) || Flat(p - game.startAt).magnitude < 3.5f || Flat(p - game.bench.position).magnitude < 3f || game.Folk.Exists(f => Flat(f.at - p).magnitude < 1.8f)) continue;
                    float bad = r;
                    foreach (var target in game.Targets)
                    {
                        // How near the way from where you start to the target it stands.
                        Vector3 to = Flat(target.at - game.startAt), off = Flat(p - game.startAt);
                        float along = Mathf.Clamp(Vector3.Dot(off, to.normalized), 0f, to.magnitude);
                        if ((off - to.normalized * along).magnitude < 1.4f) bad += 30f;
                    }
                    if (bad < least) (least, best) = (bad, p);
                }
            return best;
        }

        /// The crew and their rafts, out of sight.
        void Make(int k)
        {
            from = k;
            var isle = game.data.war.isles[k - 1];
            var colour = TribeColours.All[Mathf.Clamp(isle.colour, 0, TribeColours.All.Length - 1)];
            var spots = Shores();
            if (spots.Count == 0) { from = 0; return; }
            crew = new Camp { camps = camps, side = Side.Raiders, raid = true, from = k, index = 5, at = flag.at, flagAt = flag.at, looks = isle.tribe.design, style = Mathf.Clamp(isle.tribe.hut, 0, 3), colour = colour, leash = 110f, fights = (Fighter)k, gifts = new string[0] };
            crew.root = new GameObject("landing").transform;
            crew.root.SetParent(game.transform, false);
            // (Your flag comes down, theirs goes up.)
            flag.colour = colour;
            foreach (var p in spots)
            {
                var s = new Ship { beach = p, dock = Boat.Dock(p), away = Flat(p).normalized, raft = StrangerHuts.Raft(crew.root, colour) };
                ships.Add(s);
            }
            var guns = Guns[k - 2];
            for (int i = 0; i < guns.Length; i++)
            {
                var ship = ships[i % ships.Count];
                ship.crew.Add(camps.Settle(crew, guns[i], ship.beach, i == 0));
            }
            crew.root.gameObject.SetActive(false);
        }

        /// Two beaches near your village, apart from each other and from your own boat.
        List<Vector3> Shores()
        {
            var found = new List<Vector3>();
            var way = new List<Vector3>();
            foreach (var p in Boat.Beaches(game).OrderBy(b => Flat(b - flag.at).sqrMagnitude))
            {
                if (Flat(p - flag.at).magnitude < 17f || Flat(p - game.boat.beach).magnitude < 13f || found.Exists(f => Flat(f - p).magnitude < 11f)) continue;
                // (The sea before it is open.)
                var dock = Boat.Dock(p);
                bool open = true;
                for (float d = 0f; d < FarOut && open; d += 4f) { var q = dock + Flat(p).normalized * d; open = Island.Depth(q.x, q.z) > 0.2f && !game.island.InObstacle(new Vector3(q.x, 0f, q.z), 2.5f, out _); }
                if (!open || !game.finder.Find(p, flag.at, way)) continue;
                found.Add(p);
                if (found.Count == 2) break;
            }
            return found;
        }

        // ---------- What there is to do ----------

        /// Where they are, all together.
        public Vector3 At
        {
            get
            {
                var up = crew.soldiers.Where(s => s.Able).ToList();
                return up.Count == 0 ? flag.at : up.Aggregate(Vector3.zero, (a, s) => a + s.at) / up.Count;
            }
        }

        public (string words, Vector3 at) Goal
        {
            get
            {
                if (Soon) return ($"Wait in your village: the {Name} will be here soon", flag.at);
                if (stage == Stage.Sailing) return ($"Get ready: the {Name} are coming by sea!", ships.OrderBy(s => Flat(s.beach - You).sqrMagnitude).First().beach);
                if (Pulled) return ($"They pull down your flag! Stop them  ({Mathf.RoundToInt(Down * 100f)}%)", flag.at);
                return ($"Defend your village  ({crew.soldiers.Count(s => !s.Able)} of {crew.soldiers.Count} beaten)", Flat(You - flag.at).magnitude > 45f ? flag.at : At);
            }
        }

        // ---------- Every moment ----------

        public void Step(float dt)
        {
            clock += dt;
            // Your flag: down while they pull it, up again by itself.
            Pulled = Ashore && !(game.player.Able && Flat(You - flag.at).magnitude < StandBy) && crew.soldiers.Exists(s => s.Able && Flat(s.at - flag.at).magnitude < PullFar);
            flag.taken = !Pulled;
            flag.pace = Pulled ? 1f / PullFor : stage == Stage.Over || stage == Stage.Leaving ? 0.25f : 2f / PullFor;
            // (The one they have put up stays while they are here.)
            if (!(stage == Stage.Leaving && won == 0f && flag.raised <= 0f && t < 9f)) flag.Wave(dt); else flag.Blow();
            switch (stage)
            {
                case Stage.Waiting: Wait(dt); break;
                case Stage.Sailing: Sail(dt); break;
                case Stage.Ashore: Fight(dt); break;
                case Stage.Leaving: Leave(dt); break;
            }
        }

        void Wait(float dt)
        {
            if (crew == null) return;
            if (camps.Fighting || game.fallen > 0f) { calm = 0f; return; }
            if (game.Sailing || game.view != null || game.hud == null || game.hud.Talking || game.hud.lessons.On || Flat(You - flag.at).magnitude > NearHome) return;
            calm += dt;
            if (calm > CalmFor) Begin();
        }

        /// (show: whoever would come next, or anybody, only to look at.)
        public void Begin(bool show = false)
        {
            if (On || stage == Stage.Leaving) return;
            if (crew == null) { if (!show) return; Make(2); if (crew == null) return; }
            trial = show;
            (stage, t, won, told, half) = (Stage.Sailing, 0f, 0f, false, false);
            crew.root.gameObject.SetActive(true);
            foreach (var ship in ships) foreach (var s in ship.crew) { s.home = ship.beach; s.Again(); }
            Sail(0f);
            camps.News($"Sails! The {Name} are coming to your village!", true);
            camps.News("There is still time to change your gun at the bench.");
            game.noises.Play(Noise.Alarm);
        }

        void Sail(float dt)
        {
            t += dt;
            float k = Mathf.Clamp01(t / SailFor), far = FarOut * Mathf.Pow(1f - k, 1.35f);
            foreach (var ship in ships)
            {
                Boat.Float(ship.raft, ship.dock, ship.away, far, 0f, clock + ships.IndexOf(ship) * 2f);
                for (int i = 0; i < ship.crew.Count; i++) Ride(ship.crew[i], ship.raft.TransformPoint(StrangerHuts.Places[1 + i]), ship.raft.eulerAngles.y, 0f, dt);
            }
            if (k < 1f) return;
            // They jump off and wade to the beach, one after the other.
            bool all = true;
            foreach (var ship in ships)
            {
                var side = Vector3.Cross(Vector3.up, ship.away);
                for (int i = 0; i < ship.crew.Count; i++)
                {
                    var s = ship.crew[i];
                    if (!s.Able) continue;
                    float w = Mathf.Clamp01((t - SailFor - i * 0.35f) / WadeFor);
                    var deck = ship.raft.TransformPoint(StrangerHuts.Places[1 + i]);
                    var up = Shore(ship, side, i);
                    if (w <= 0f) { all = false; continue; }
                    var p = Vector3.Lerp(deck, up, w);
                    float feet = Mathf.Max(Island.Height(p.x, p.z), Island.SeaY - 0.45f), hop = Mathf.Clamp01(w / 0.35f);
                    p.y = w < 0.35f ? Mathf.Lerp(deck.y, feet, hop) + 0.7f * Mathf.Sin(hop * Mathf.PI) : feet;
                    if (w < 1f)
                    {
                        all = false;
                        Ride(s, p, Quaternion.LookRotation(-ship.away).eulerAngles.y, w < 0.35f ? 0f : Flat(up - deck).magnitude / WadeFor, 0f);
                        if (w > 0.35f && Island.Depth(p.x, p.z) > 0.05f && game.look.puffs.R(0f, 1f) < dt * 9f) game.look.puffs.Burst(new Vector3(p.x, Island.SeaY + 0.05f, p.z), 0.25f, 4, 1.6f, 0.5f, 0.2f, new Color(0.9f, 0.97f, 1f, 0.6f), 5f);
                    }
                    else if (s.deck.HasValue)
                    {
                        s.deck = null;
                        s.home = up;
                        s.PutAt(up, Quaternion.LookRotation(Flat(flag.at - up)).eulerAngles.y);
                        s.Alarm(flag.at, i > 0);
                    }
                }
            }
            // (Those shot on the way are gone.)
            if (!all) return;
            (stage, t) = (Stage.Ashore, 0f);
            if (!crew.Empty) camps.News($"The {Name} have landed. They want to pull down your flag!", true);
        }

        Vector3 Shore(Ship ship, Vector3 side, int i)
        {
            var p = game.Ground(ship.beach - ship.away * 1.5f + side * ((i % 2 == 0 ? 1f : -1f) * (0.9f + i / 2 * 1.4f)));
            return game.finder.Stands(p) ? p : game.finder.Snap(p, 5f, out var free) ? free : ship.beach;
        }

        /// It stands on the raft, or jumps off it; and falls over there when it has been hit too often.
        void Ride(Soldier s, Vector3 p, float facing, float pace, float dt)
        {
            if (s.mood == Soldier.Mood.Gone) return;
            s.deck = p.y;
            if (s.mood == Soldier.Mood.Down) { s.at = p; s.Step(dt); return; }
            s.CarryAt(p, facing, pace, dt);
        }

        void Fight(float dt)
        {
            t += dt;
            crew.Step(dt, You);
            // (On to your flag, until they see somebody.)
            foreach (var s in crew.soldiers) if (s.Able && (s.unseen > 2.5f || s.mood < Soldier.Mood.Fight)) s.March(flag.at);
            if (Pulled && !told) { told = true; camps.News("They pull down your flag! Beat them, or stand by it.", true); }
            if (Down > 0.5f && !half) { half = true; camps.News("Your flag is down, and theirs goes up!", true); game.noises.Play(Noise.Flag, flag.at + Vector3.up * 2f); }
            if (flag.raised <= 0f) { Lost(); return; }
            if (!crew.Empty) return;
            won += dt;
            if (won > 1.6f) Won();
        }

        Isle Isle => game.data.war.isles[from - 1];

        void Won()
        {
            (stage, t) = (Stage.Leaving, 0f);
            camps.News($"The {Name} are beaten! Your village is safe.");
            game.noises.Play(Noise.Cheer, flag.at);
            if (trial) return;
            Isle.came++;
            Isle.repelled = true;
            camps.News("Their town has one guard fewer now.");
            camps.squad.New();
            game.Save();
        }

        /// Your flag is down, or you are beaten.
        void Lost(bool fallen = false)
        {
            (stage, t, won) = (Stage.Leaving, 0f, 0f);
            foreach (var s in crew.soldiers) if (s.Able) s.RunHome();
            if (trial) { camps.News($"The {Name} have your flag!", true); return; }
            Isle.came++;
            if (Isle.camps.Count > 0) Isle.camps.RemoveAt(Isle.camps.Count - 1);
            camps.News($"The {Name} {(fallen ? "were too strong" : "have your flag")}! They won back one of their camps.", true);
            game.Save();
        }

        /// The rafts go out to sea again, with those who are left.
        void Leave(float dt)
        {
            t += dt;
            crew.Step(dt, You);
            float k = Mathf.Clamp01((t - 6f) / 16f);
            foreach (var ship in ships) Boat.Float(ship.raft, ship.dock, ship.away, FarOut * k * k, Mathf.SmoothStep(0f, 1f, (t - 6f) / 4f), clock);
            if (k >= 1f) Gone();
        }

        void Gone()
        {
            // (After one that was only shown, the real one may still come.)
            stage = trial && Next == from ? Stage.Waiting : Stage.Over;
            calm = 0f;
            crew.root.gameObject.SetActive(false);
            foreach (var s in crew.soldiers) s.Mark(false);
        }

        /// You were beaten: when you wake up they have gone, and your flag is up again.
        public void Again()
        {
            bool here = On;
            if (here) Lost(true);
            if (here || stage == Stage.Leaving) Gone();
            calm = 0f;
            Pulled = false;
            flag.taken = true;
            flag.raised = 1f;
            flag.Wave(0f);
        }
    }
}

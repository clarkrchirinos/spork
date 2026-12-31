using System;
using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// How things stand with a tribe from over the sea.
    public enum Standing { AtSea, Sailing, Settling, Stranger, Friend, PaysYou, Left, JoinedYou }
    /// What a tribe can ask of you.
    public enum Ask { None, Bring, Lost, Help }

    /// Something a tribe asks for now. (Kinds are saved as numbers.)
    [Serializable]
    public class Favour
    {
        public int ask, good, much;
        /// How long they still wait for it; how far their hut is; which of them is lost.
        public float left, progress;
        public int lost = -1;
        public Vector3 at;
        public Ask Ask => (Ask)ask;
        public Good Good => (Good)good;
    }

    /// One of the four strange tribes of a game. What is public and not marked is saved.
    [Serializable]
    public class StrangerTribe
    {
        public TribeEntry entry;
        public int standing, hearts, people;
        /// Which of TribeColours is its own (-1: none yet, as in a game saved before they had colours).
        public int colour = -1;
        public Color Colour => TribeColours.All[Mathf.Max(0, colour)];
        /// Where its raft lands, and where its fire is.
        public Vector3 landing, at;
        public List<Vector3> huts = new List<Vector3>();
        /// Where its members were when the game was saved.
        public List<Vector3> spots = new List<Vector3>();
        /// The ideas of yours that won a heart; the gift was given.
        public List<int> liked = new List<int>();
        public bool gifted;
        public Favour favour = new Favour();
        /// Until it asks for something; how long ago it landed; how long its hearts have been full.
        public float wait, landed, full;
        /// How long you have been friends.
        public float friends;

        /// Until they have calmed down after an attack; until they raid you; until they pay; until a young one hatches.
        public float angry, raidIn = -1f, payIn, eggIn = Strangers.YoungEvery;
        /// The feast they are asked to: how far it is, how long that has been going on, whether they mean to betray you, and
        /// what gives them away.
        public int feast;
        public float feastClock;
        public bool betrays;
        public List<int> signs = new List<int>();
        /// What they took from you (in the order of Good), how each member was when the game was saved, and the chief's rest.
        public int[] stores = new int[Village.Kinds];
        public List<float> healths = new List<float>(), growns = new List<float>();
        public float resting;

        /// The raid under way: how many set off, how many of them died, and how much food got away.
        [NonSerialized] public int raid, raidLost, took;
        /// The chief is on its knees, and waits for what you decide.
        [NonSerialized] public bool begging;
        [NonSerialized] public Village village;
        [NonSerialized] public Transform raft;
        [NonSerialized] public float clock, nextFollow;
        [NonSerialized] public List<Transform> models;
        /// What members of yours are bringing them, and the thing to work at for a favour.
        [NonSerialized] public List<Worksite> carries;
        [NonSerialized] public Worksite site;
        [NonSerialized] public Transform newHut;
        [NonSerialized] public Sprite face;

        public Standing Standing => (Standing)standing;
        /// They live on the island (and haven't left it, or joined you).
        public bool Here => Standing == Standing.Stranger || Standing == Standing.Friend || Standing == Standing.PaysYou;
        /// It is decided for good how things are between you.
        public bool Settled => standing > (int)Standing.Stranger;
        public bool Angry => angry > 0f;
        public bool Raiding => raid > 0;
        public bool CanBeAttacked => Standing == Standing.Stranger && village != null;
        public bool Full => hearts >= Strangers.Hearts;
        public string Name => entry.name;
        public Member Lost => favour.Ask == Ask.Lost && village != null && favour.lost >= 0 && favour.lost < village.members.Count ? village.members[favour.lost] : null;
    }

    /// The four strange tribes: they come over the sea on rafts, one after the other, and settle on the beaches. Favours, ideas
    /// they like and a gift win their hearts.
    public partial class Strangers : MonoBehaviour
    {
        public const int Hearts = 4, FirstPeople = 5, GiftShells = 10, Helpers = 3, MostHuts = 5;
        /// The first raft; the next one this long after the last landed, or this long after its hearts were full.
        public const float FirstRaft = 75f, NextRaft = 240f, AfterFull = 30f;
        public const float SailTime = 18f, SailFrom = 95f, SettleTime = 30f;
        /// How often they ask for something, how long they wait for it, and how long one builder takes for their hut.
        public const float AskEvery = 90f, AskFor = 300f, HelpTime = 75f;

        public List<StrangerTribe> tribes = new List<StrangerTribe>();
        public float clock;
        /// Nobody comes (while the island is full of a stand-in crowd).
        public bool off;
        TribeStageGame game;
        System.Random rnd = new System.Random(1);
        float nextLook;

        public void Init(TribeStageGame g) => game = g;

        public static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        float R() => (float)rnd.NextDouble();

        /// A new game: which four come, and where each lands (the nearest beach first).
        public void Begin(int seed)
        {
            rnd = new System.Random(seed);
            clock = 0f;
            tribes.Clear();
            var spots = game.finder.Landings(TribeLibrary.PerGame).OrderBy(p => Flat(p, game.home.at)).ToList();
            var picked = TribeLibrary.Pick(spots.Count, rnd);
            for (int i = 0; i < spots.Count; i++) tribes.Add(new StrangerTribe { entry = picked[i], landing = spots[i], at = Site(spots[i]), people = FirstPeople + i });
            Colours();
        }

        /// Gives everyone who has none yet a colour that nobody else has, you included.
        void Colours()
        {
            var fiery = tribes.FirstOrDefault(t => t.entry.name == TribeColours.Fiery);
            if (fiery != null) fiery.colour = TribeColours.Fire(game.home.colour);
            foreach (var t in tribes)
            {
                if (t == fiery) continue;
                var taken = new HashSet<int>(tribes.Where(o => o != t).Select(o => o.colour)) { game.home.colour };
                if (t.colour < 0 || taken.Contains(t.colour)) t.colour = TribeColours.For(t.entry.design, taken);
            }
        }

        // ---------- Your own raft ----------

        /// The same as theirs, in your colour. It lies at the nearest free beach once somebody has thought of rafts. (Sailing on
        /// it is still to come.)
        public Transform homeRaft;
        Vector3 homeBeach;

        void StepHomeRaft()
        {
            if (!game.home.Knows(Idea.Rafts)) return;
            if (homeRaft == null)
            {
                float least = float.MaxValue;
                for (int a = 0; a < 360; a += 3)
                {
                    var way = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
                    var p = Ground(way.x * Island.CoastAt(way.x, way.y) * 0.94f, way.y * Island.CoastAt(way.x, way.y) * 0.94f);
                    float far = Flat(p, game.home.at);
                    if (far > least || tribes.Any(t => Flat(t.landing, p) < 25f) || !game.finder.Snap(p, 3f, out _)) continue;
                    (least, homeBeach) = (far, p);
                }
                if (least == float.MaxValue) return;
                homeRaft = StrangerHuts.Raft(transform, game.home.Colour);
            }
            Afloat(homeRaft, homeBeach, 1f);
        }

        // ---------- Where they settle ----------

        bool Dry(Vector3 p, float r)
        {
            for (int i = 0; i <= 8; i++)
            {
                float a = i * Mathf.PI / 4f, k = i == 8 ? 0f : r, x = p.x + Mathf.Cos(a) * k, z = p.z + Mathf.Sin(a) * k;
                if (Island.Depth(x, z) > -0.2f || Island.Normal(x, z).y < 0.88f) return false;
            }
            return true;
        }

        bool Clear(Vector3 p, float r) => Dry(p, r) && !game.island.InObstacle(p, r, out _) && game.finder.Snap(p, 3f, out _);

        static Vector3 Ground(float x, float z) => new Vector3(x, Island.Height(x, z), z);

        /// The best place for a village near a landing: a clear spot with the most room for huts round it.
        Vector3 Site(Vector3 landing)
        {
            var inland = -new Vector3(landing.x, 0f, landing.z).normalized;
            var best = landing;
            float most = float.MinValue;
            for (float far = 9f; far <= 45f; far += 4f)
                for (int turn = -75; turn <= 75; turn += 15)
                {
                    var d = Quaternion.Euler(0f, turn, 0f) * inland * far;
                    var p = Ground(landing.x + d.x, landing.z + d.z);
                    if (!Clear(p, 3f)) continue;
                    int room = 0;
                    for (int i = 0; i < 12; i++) { float a = i * Mathf.PI / 6f; if (Clear(Ground(p.x + Mathf.Cos(a) * 8.5f, p.z + Mathf.Sin(a) * 8.5f), StrangerHuts.Radius)) room++; }
                    float score = Mathf.Min(room, 9) - far * 0.06f;
                    if (score > most) { most = score; best = p; }
                }
            return best;
        }

        /// A place for one more hut round their fire, or null.
        public Vector3? HutSpot(StrangerTribe t)
        {
            for (float r = 8f; r < 24f; r += 1.5f)
                for (int i = 0; i < 20; i++)
                {
                    float a = (i * 7 % 20) * Mathf.PI / 10f;
                    var p = Ground(t.at.x + Mathf.Cos(a) * r, t.at.z + Mathf.Sin(a) * r);
                    if (Clear(p, StrangerHuts.Radius + 0.4f) && t.huts.All(h => Flat(h, p) > StrangerHuts.Radius * 2f + 1.8f)) return p;
                }
            return null;
        }

        Transform PutHut(StrangerTribe t, Vector3 at)
        {
            var hut = StrangerHuts.Hut(t.entry.hut, t.village.transform, t.Colour);
            var d = t.at - at;
            d.y = 0f;
            hut.SetPositionAndRotation(at, Quaternion.LookRotation(d));
            game.island.obstacles.Add(new Island.Obstacle { at = new Vector2(at.x, at.z), radius = StrangerHuts.Radius, top = at.y + 4f, foot = at.y, model = hut });
            game.finder.Changed(at, StrangerHuts.Radius + 2f);
            // Whoever stands there steps aside.
            foreach (var m in game.everyone)
                if (!m.aboard && Flat(m.Position, at) < StrangerHuts.Radius + m.Radius && game.finder.Snap(at + (m.Position - at + Vector3.forward * 0.01f).normalized * (StrangerHuts.Radius + m.Radius + 0.5f), 5f, out var p)) m.transform.position = p;
            return hut;
        }

        static void Rise(Transform hut, float k) => hut.localScale = new Vector3(Mathf.Lerp(0.8f, 1f, k), Mathf.Lerp(0.02f, 1f, Mathf.SmoothStep(0f, 1f, k)), Mathf.Lerp(0.8f, 1f, k));

        // ---------- Coming over the sea ----------

        static void Dock(Vector3 landing, out Vector3 at, out Vector3 away)
        {
            away = new Vector3(landing.x, 0f, landing.z).normalized;
            at = landing;
            for (int i = 0; i < 120 && Island.Depth(at.x, at.z) < 0.35f; i++) at += away * 0.4f;
            at += away * 3f;
            at.y = Island.SeaY;
        }

        void Settle(StrangerTribe t, int people)
        {
            t.village = game.NewVillage(t.Name, t.at, false);
            t.village.guests = game;
            t.village.tribe = t;
            t.village.colour = t.colour;
            t.models = new List<Transform>();
            t.carries = new List<Worksite>();
            for (int i = 0; i < people; i++) game.Join(t.village, t.entry.design, i == 0 ? Job.None : (Job)(1 + (i - 1) % 4), i == 0).seed += 131 * (tribes.IndexOf(t) + 1);
            t.face = Face(t.entry.design, t.Colour, t.entry.hut);
        }

        void PutRaft(StrangerTribe t, float k)
        {
            if (t.raft == null) t.raft = StrangerHuts.Raft(transform, t.Colour);
            Afloat(t.raft, t.landing, k);
        }

        /// k: 0 far out at sea, 1 at the beach.
        void Afloat(Transform raft, Vector3 landing, float k)
        {
            Dock(landing, out var dock, out var away);
            float back = (1f - k) * (1f - k) * SailFrom, sway = Mathf.Lerp(1f, 0.25f, k);
            raft.SetPositionAndRotation(dock + away * back + Vector3.up * (0.1f + 0.09f * sway * Mathf.Sin(clock * 1.7f)), Quaternion.LookRotation(-away) * Quaternion.Euler(2.2f * sway * Mathf.Sin(clock * 1.3f), 0f, 3f * sway * Mathf.Sin(clock * 1.1f + 1f)));
        }

        void SetSail(StrangerTribe t)
        {
            t.standing = (int)Standing.Sailing;
            t.clock = 0f;
            Settle(t, t.people);
            PutRaft(t, 0f);
            foreach (var m in t.village.members) m.Board(true);
            Aboard(t);
            game.hud.Event("A sail on the sea! Strangers are coming. Click their sign at the top to see them.", 8f);
        }

        static void Aboard(StrangerTribe t)
        {
            for (int i = 0; i < t.village.members.Count; i++)
                t.village.members[i].transform.SetPositionAndRotation(t.raft.TransformPoint(StrangerHuts.Places[i % StrangerHuts.Places.Length]), t.raft.rotation);
        }

        void Land(StrangerTribe t)
        {
            t.standing = (int)Standing.Settling;
            t.clock = 0f;
            for (int i = 0; i < t.village.members.Count; i++)
            {
                var m = t.village.members[i];
                m.Board(false);
                m.transform.position = game.finder.Snap(t.landing + new Vector3(Mathf.Cos(i * 2.4f), 0f, Mathf.Sin(i * 2.4f)) * (0.8f + i * 0.5f), 8f, out var p) ? p : t.landing;
                m.Order(t.village.Seat(m, out var seat) ? seat : t.at);
            }
            for (int i = 0; i < (t.people + 2) / 3; i++)
                if (HutSpot(t) is Vector3 spot) { t.huts.Add(spot); t.models.Add(PutHut(t, spot)); Rise(t.models[i], 0f); }
        }

        void StepSettling(StrangerTribe t, float dt)
        {
            var v = t.village;
            if (!v.HasFire && (t.clock > 14f || Flat(v.Chief.Position, t.at) < 7f)) { v.LightFire(); v.burning = 0.05f; }
            if (v.HasFire) v.burning = Mathf.MoveTowards(v.burning, 1f, dt * 0.4f);
            for (int i = 0; i < t.models.Count; i++) Rise(t.models[i], Mathf.Clamp01((t.clock - 9f - i * 4f) / 11f));
            if (t.clock < SettleTime) return;
            v.burning = 1f;
            t.standing = (int)Standing.Stranger;
            t.wait = 20f;
            game.hud.Event("The " + t.Name + " have made a home on your island. Click their village to meet them.", 8f);
        }

        /// The first that hasn't come yet, or null.
        StrangerTribe Next => tribes.Find(t => t.Standing == Standing.AtSea);
        public StrangerTribe Newest => tribes.FindLast(t => t.Standing != Standing.AtSea);

        bool Due()
        {
            var last = Newest;
            return last == null ? clock >= FirstRaft : (last.Here || last.Settled) && (last.landed >= NextRaft || last.full >= AfterFull);
        }

        public void Step(float dt)
        {
            if (off || dt <= 0f) return;
            clock += dt;
            sinceRaid += dt;
            if (Next != null && Due()) SetSail(Next);
            bool look = clock >= nextLook;
            if (look) nextLook = clock + 1f;
            StepHomeRaft();
            StepSpread();
            foreach (var t in tribes)
            {
                if (t.Standing == Standing.AtSea) continue;
                t.clock += dt;
                if (t.Standing == Standing.Sailing)
                {
                    PutRaft(t, Mathf.Clamp01(t.clock / SailTime));
                    Aboard(t);
                    game.sounds.Rafting(t.raft.position);
                    if (t.clock >= SailTime) Land(t);
                    continue;
                }
                t.landed += dt;
                if (t.Full || t.Settled) t.full += dt;
                if (t.Standing == Standing.Left) { StepLeaving(t); continue; }
                if (t.village == null) continue;
                PutRaft(t, 1f);
                t.village.Flicker(dt);
                if (t.Standing == Standing.Settling) { StepSettling(t, dt); continue; }
                StepYoung(t, dt);
                if (t.Standing == Standing.PaysYou || t.Standing == Standing.Friend) { StepPaying(t, dt); continue; }
                if (t.Standing == Standing.Stranger) { StepRaid(t, dt); StepFeast(t, dt); }
                // (Nobody asks a favour of somebody who has just hit them.)
                if (t.Angry) { t.angry -= dt; continue; }
                if (look) LookAtIdeas(t);
                StepFavour(t, dt);
            }
        }

        // ---------- Hearts ----------

        void Heart(StrangerTribe t, string why)
        {
            if (t.Full) return;
            t.hearts++;
            game.hud.Event(why + (t.Full ? " All four hearts! The " + t.Name + " love your tribe." : " A heart from the " + t.Name + ": " + t.hearts + " of " + Hearts + "."), 7f);
        }

        /// You drove the giant away from their village.
        public void GiantGone(StrangerTribe t)
        {
            if (t.Standing == Standing.Stranger && !t.Angry && !t.Full) Heart(t, "You drove the giant off!");
            else game.hud.Event("You drove the giant off! The " + t.Name + " are safe.", 7f);
        }

        /// An idea of yours that they like wins a heart, once each.
        void LookAtIdeas(StrangerTribe t)
        {
            foreach (int idea in Ideas.Liked(t.entry.likes))
            {
                if (t.liked.Contains(idea) || !game.home.Knows((Idea)idea)) continue;
                t.liked.Add(idea);
                Heart(t, "They love that you know about " + Ideas.Name((Idea)idea).ToLowerInvariant() + "!");
            }
        }

        // ---------- Favours ----------

        static readonly Good[] Any = { Good.Food, Good.Wood, Good.Stone, Good.Shell };
        static readonly Good[][] Wants = { new[] { Good.Food, Good.Shell }, new[] { Good.Stone, Good.Shell }, new[] { Good.Shell, Good.Wood }, new[] { Good.Wood, Good.Food } };

        void StepFavour(StrangerTribe t, float dt)
        {
            var f = t.favour;
            if (f.Ask == Ask.None)
            {
                if (t.Full || (t.wait -= dt) > 0f) return;
                // Half the time they ask for goods; the grumpy and the proud rather more often.
                float k = R();
                float goods = t.entry.Mood == TribeMood.Grumpy || t.entry.Mood == TribeMood.Proud ? 0.6f : 0.4f;
                AskFrom(t, k < goods ? Ask.Bring : k < goods + (1f - goods) * 0.5f ? Ask.Lost : Ask.Help);
                return;
            }
            var leader = Leader(t);
            if (f.Ask == Ask.Lost && leader != null) Follow(t, leader);
            bool busy = leader != null || f.Ask == Ask.Bring && Carrying(t, false) || f.Ask == Ask.Help && game.home.members.Exists(m => m.site == t.site);
            if (busy || (f.left -= dt) > 0f) return;
            game.hud.Event("The " + t.Name + " gave up waiting. They will ask for something else.", 5f, true);
            End(t);
        }

        /// They ask for this now (for goods instead, if it can't be).
        public void AskFrom(StrangerTribe t, Ask ask, Good? good = null)
        {
            End(t);
            var f = t.favour = new Favour { left = AskFor };
            if (ask == Ask.Lost)
            {
                // (Never one that is on its way to you, or not grown up.)
                var may = Enumerable.Range(1, t.village.members.Count - 1).Where(i => t.village.members[i].CanFight && t.village.members[i].trip == Member.Trip.None).ToList();
                for (int tries = 0; may.Count > 0 && tries < 300 && f.lost < 0; tries++)
                {
                    float a = R() * Mathf.PI * 2f, r = 40f + R() * 70f;
                    var p = Ground(t.at.x + Mathf.Cos(a) * r, t.at.z + Mathf.Sin(a) * r);
                    if (Island.Out(p.x, p.z) > 0.9f || Flat(p, game.home.at) < 30f || !Clear(p, 1.5f) || !game.finder.Snap(p, 2f, out var spot)) continue;
                    f.lost = may[rnd.Next(may.Count)];
                    f.at = spot;
                }
                if (f.lost < 0) ask = Ask.Bring;
            }
            if (ask == Ask.Help)
            {
                var spot = t.huts.Count < MostHuts ? HutSpot(t) : null;
                if (spot.HasValue) f.at = spot.Value; else ask = Ask.Bring;
            }
            if (ask == Ask.Bring)
            {
                f.good = (int)(good ?? (R() < 0.75f ? Wants[t.entry.mood][rnd.Next(2)] : Any[rnd.Next(4)]));
                f.much = 10 + 5 * rnd.Next(3);
            }
            f.ask = (int)ask;
            StartFavour(t);
        }

        /// Puts what belongs to the favour on the island.
        void StartFavour(StrangerTribe t)
        {
            var f = t.favour;
            if (f.Ask == Ask.Lost)
            {
                var m = t.Lost;
                m.Lost(f.at);
                t.site = new Worksite { work = Work.Lead, prey = m, tribe = t, at = f.at, radius = 1f };
            }
            else if (f.Ask == Ask.Help)
            {
                t.newHut = PutHut(t, f.at);
                Rise(t.newHut, Mathf.Max(0.12f, f.progress));
                t.site = new Worksite { work = Work.Help, tribe = t, at = f.at, radius = StrangerHuts.Radius, middle = f.at + Vector3.up, size = StrangerHuts.Radius };
            }
            if (t.site != null) game.sites.all.Insert(0, t.site);
        }

        /// The favour is over, done or not; the next one comes in a while.
        void End(StrangerTribe t)
        {
            var lost = t.Lost;
            if (lost != null) lost.Found();
            if (t.site != null) game.sites.all.Remove(t.site);
            t.site = null;
            if (t.newHut != null)
            {
                // Not finished: the posts are taken down again.
                var at = new Vector2(t.favour.at.x, t.favour.at.z);
                game.island.obstacles.RemoveAll(o => o.at == at);
                game.finder.Changed(t.favour.at, StrangerHuts.Radius + 2f);
                CellAssets.Kill(t.newHut.gameObject);
                t.newHut = null;
            }
            t.favour = new Favour();
            t.wait = AskEvery;
        }

        // ---------- Bringing ----------

        public bool Carrying(StrangerTribe t, bool gift) => t.carries != null && t.carries.Exists(c => c.gift == gift);

        /// Members who can be sent now: those who are picked first, then the nearest, rather ones without a job.
        List<Member> Free(Vector3 to, int most) => game.home.members.Where(m => m.CanFight && m.state != Member.State.Fighting && m.load == 0 && !(m.state == Member.State.Ordered && m.task != Member.Task.None))
            .OrderBy(m => (game.orders.picked.Contains(m) ? 0f : m.chief ? 3000f : m.job == Job.None ? 1000f : 2000f) + Flat(m.Position, to) * 0.5f).Take(most).ToList();

        /// Somebody sets off with what they asked for, or with the gift. If not, says why.
        public bool Send(StrangerTribe t, bool gift, out string why)
        {
            why = null;
            var good = gift ? Good.Shell : t.favour.Good;
            int much = gift ? GiftShells : t.favour.much;
            if (t.Angry || t.Settled) why = "They don't want anything from you now.";
            else if (Carrying(t, gift)) why = "Somebody is on the way there already.";
            else if (gift && (t.gifted || !game.home.Knows(Idea.Gifts))) why = "Not now.";
            else if (!gift && t.favour.Ask != Ask.Bring) why = "They don't ask for that any more.";
            else if (!game.home.Has((good, much))) why = "You have " + game.home.Count(good) + " " + Name(good) + ". They want " + much + ".";
            var who = why == null ? Free(game.home.at, 1).FirstOrDefault() : null;
            var site = new Worksite { work = Work.Bring, tribe = t, gift = gift, good = good, much = much, at = t.at, radius = 2.2f };
            var spot = Vector3.zero;
            if (why == null && who == null) why = "Everybody is busy.";
            if (why == null && !game.sites.Spot(site, who, out spot)) why = "They can't get there on foot.";
            if (why != null) return false;
            game.home.Pay((good, much));
            who.OrderWork(site, spot);
            who.wear.Carry(good);
            t.carries.Add(site);
            return true;
        }

        public static string Name(Good g) => g == Good.Shell ? "shells" : g.ToString().ToLowerInvariant();

        /// What was carried is there.
        public void Arrived(Worksite s)
        {
            var t = s.tribe;
            s.done = true;
            t.carries.Remove(s);
            if (t.Angry || t.Settled) { game.home.Put(s.good, s.much); return; }
            if (s.gift) { t.gifted = true; Heart(t, "What a lovely gift!"); return; }
            if (t.favour.Ask != Ask.Bring || t.favour.Good != s.good) { game.home.Put(s.good, s.much); return; }
            End(t);
            Heart(t, "Thank you for the " + Name(s.good) + "!");
        }

        /// Whoever carried it was sent elsewhere: it goes back to your stores.
        public void Dropped(Worksite s)
        {
            if (!s.tribe.carries.Remove(s)) return;
            game.home.Put(s.good, s.much);
            game.hud.Event("They turned round. The " + Name(s.good) + (s.good == Good.Shell ? " are" : " is") + " back in your village.", 4f);
        }

        /// What is on its way (it counts as yours in a saved game).
        public int OnTheWay(Good g) => tribes.Sum(t => t.carries == null ? 0 : t.carries.Where(c => c.good == g).Sum(c => c.much));

        // ---------- Helping to build ----------

        /// Three members go and help. False if nobody can.
        public bool SendHelp(StrangerTribe t)
        {
            if (t.favour.Ask != Ask.Help) return false;
            int sent = 0;
            foreach (var m in Free(t.at, Helpers))
                if (m.site != t.site && game.sites.Spot(t.site, m, out var spot)) { m.OrderWork(t.site, spot); sent++; }
            return sent > 0;
        }

        /// Somebody helps for a moment. True if that finished it.
        public bool Raise(StrangerTribe t, float secs)
        {
            if (t.favour.Ask != Ask.Help) return true;
            t.favour.progress = Mathf.Min(1f, t.favour.progress + secs / HelpTime);
            Rise(t.newHut, Mathf.Max(0.12f, t.favour.progress));
            if (t.favour.progress < 1f) return false;
            t.huts.Add(t.favour.at);
            t.models.Add(t.newHut);
            t.newHut = null;
            End(t);
            Heart(t, "What a fine hut!");
            return true;
        }

        // ---------- Somebody lost ----------

        /// The member of yours that leads the lost one home, or null.
        public Member Leader(StrangerTribe t) => t.favour.Ask == Ask.Lost ? game.home.members.Find(m => m.site == t.site && m.task == Member.Task.Doing) : null;

        void Follow(StrangerTribe t, Member leader)
        {
            var m = t.Lost;
            t.favour.at = m.Position;
            if (clock < t.nextFollow || m.WantsWay || Flat(m.Position, leader.Position) < m.Radius + leader.Radius + 1.2f) return;
            t.nextFollow = clock + 0.8f;
            if (game.finder.Snap(leader.Position, 3f, out var to)) m.GoTo(to);
        }

        public void LedHome(StrangerTribe t)
        {
            if (t.favour.Ask != Ask.Lost) return;
            End(t);
            Heart(t, "Home again!");
        }

        /// Where the lost one is, in words.
        public string Where(StrangerTribe t)
        {
            var p = t.Lost.Position;
            if (Flat(p, new Vector3(Island.LakeSpot.x, 0f, Island.LakeSpot.y)) < Island.LakeRadius * 1.5f) return "by the lake";
            return Island.AreaAt(p.x, p.z) switch { Area.Beach => "in the purple grass near the beach", Area.Forest => "in the blue forest", _ => "up in the orange hills" };
        }

        // ---------- Looking ----------

        /// The tribe whose village (its fire, a hut or one of its members) the pointer is on, or null.
        public StrangerTribe Under(Ray ray)
        {
            float ground = LandCamera.GroundUnder(ray, out var hit) ? (hit - ray.origin).magnitude + 2f : 600f, best = float.MaxValue;
            StrangerTribe found = null;
            foreach (var t in tribes)
            {
                if (t.village == null) continue;
                void Try(Vector3 middle, float r)
                {
                    float along = Vector3.Dot(middle - ray.origin, ray.direction);
                    if (along <= 0f || along > ground + r || along - r >= best || (ray.GetPoint(along) - middle).magnitude > Mathf.Max(r, along * 0.012f)) return;
                    best = along - r;
                    found = t;
                }
                foreach (var h in t.huts) Try(h + Vector3.up * 1.4f, StrangerHuts.Radius);
                if (t.village.HasFire) Try(t.at + Vector3.up * 0.7f, 1.6f);
                foreach (var m in t.village.members) Try(m.Middle, Mathf.Max(m.Radius, m.Height * 0.5f));
            }
            return found;
        }

        /// The fire nearest to what one looks at: yours, or a stranger's.
        public Vector3 NearestFire(Vector3 focus, Vector3 home)
        {
            var best = home;
            foreach (var t in tribes)
                if (t.village != null && t.village.HasFire && Flat(t.at, focus) < Flat(best, focus)) best = t.at;
            return best;
        }

        /// What could be done for them next, or null.
        public string Goal()
        {
            var foe = tribes.Find(o => o.Raiding);
            if (foe != null) return "The " + foe.Name + " are raiding you! Pick your fighters, then click a raider.";
            if (Feasting != null) return FeastGoal();
            var t = tribes.Find(o => o.Here && o.favour.Ask != Ask.None);
            if (t == null) return FeastGoal();
            return t.favour.Ask switch
            {
                Ask.Bring => "The " + t.Name + " would like " + t.favour.much + " " + Name(t.favour.Good) + ". Click their sign at the top.",
                Ask.Lost => "One of the " + t.Name + " is lost " + Where(t) + ". Find the one with the ? and lead it home.",
                _ => "The " + t.Name + " need help with a hut. Click their sign at the top.",
            };
        }

        /// For testing: the newest tribe's hearts fill, or if they are full (or nobody is here) the next raft comes.
        public void LevelUp()
        {
            var last = Newest;
            if (last != null && !last.Here && !last.Settled) return;
            if (last != null && !last.Full && !last.Settled)
            {
                last.hearts = Hearts;
                last.angry = 0f;
                End(last);
                game.hud.Event("All four hearts! The " + last.Name + " love your tribe.", 6f);
            }
            else if (Next != null) SetSail(Next);
        }

        // ---------- The chief's face ----------

        /// A little picture of a chief, taken by daylight out of everybody's sight.
        Sprite Face(CreatureDesign like, Color colour, int style)
        {
            var stand = new GameObject("portrait");
            stand.transform.position = new Vector3(0f, -400f, 0f);
            var body = stand.AddComponent<CreatureBody>();
            body.Build(like);
            Headdress.Put(body, colour, style);
            TribeDress.Put(body, style, colour);
            body.Animate(1.5f);
            var head = body.Torso.TransformPoint(body.Surface(0.88f, 0f, out _)) + Vector3.up * 0.1f * body.PartSize;
            return Photo(stand, head + new Vector3(0.55f, 0.18f, 1f).normalized * (3.3f * body.PartSize), head);
        }

        /// A picture of something that stands far below the island, by day; it is taken away afterwards.
        public Sprite Photo(GameObject stand, Vector3 from, Vector3 at)
        {
            var cam = new GameObject("portrait camera").AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.35f, 0.62f, 0.68f);
            cam.fieldOfView = 26f;
            cam.farClipPlane = 60f;
            cam.transform.position = from;
            cam.transform.LookAt(at);
            float time = game.day.time;
            game.day.time = 0.1f;
            game.day.Step(0f, stand.transform.position);
            var fire = Shader.GetGlobalColor("_SporkFireColor");
            Firelight.Dark();
            var rt = new RenderTexture(160, 160, 24, RenderTextureFormat.ARGB32);
            var was = RenderTexture.active;
            UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam, new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = rt });
            RenderTexture.active = rt;
            var tex = new Texture2D(160, 160, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            tex.ReadPixels(new Rect(0, 0, 160, 160), 0, 0);
            tex.Apply();
            RenderTexture.active = was;
            rt.Release();
            CellAssets.Kill(rt);
            Shader.SetGlobalColor("_SporkFireColor", fire);
            game.day.time = time;
            game.day.Step(0f, game.view.focus);
            CellAssets.Kill(cam.gameObject);
            CellAssets.Kill(stand);
            return Sprite.Create(tex, new Rect(0, 0, 160, 160), Vector2.one * 0.5f);
        }

        // ---------- Saving ----------

        public void SaveTo(TribeSave s)
        {
            s.sinceStart = clock;
            s.sinceRaid = sinceRaid;
            foreach (var t in tribes)
            {
                t.spots.Clear();
                t.healths.Clear();
                t.growns.Clear();
                t.resting = t.village != null && t.village.Chief is Member chief && chief.Beaten ? Mathf.Max(1f, chief.resting) : 0f;
                if (t.village == null || t.Standing == Standing.Sailing || !t.Here && t.Standing != Standing.Settling) continue;
                foreach (var m in t.village.members)
                {
                    if (!m.Fit && !m.Beaten) continue;
                    // (A raid under way starts again a little later, from home. What was taken is still in your store.)
                    // (Guests go on from where they were.)
                    bool away = m.trip != Member.Trip.None && !m.Guest && t.village.Seat(m, out _);
                    t.spots.Add(away && t.village.Seat(m, out var seat) ? seat : m.Position);
                    t.healths.Add(m.health);
                    t.growns.Add(m.grown);
                    if (m.Raiding && m.load > 0) s.goods[(int)m.carrying] += m.load;
                }
                if (t.Raiding) t.raidIn = 45f;
            }
            s.strangers = tribes;
            foreach (Good g in Enum.GetValues(typeof(Good))) s.goods[(int)(g == Good.Food ? Good.Fruit : g)] += OnTheWay(g);
        }

        public void Restore(TribeSave s)
        {
            rnd = new System.Random(unchecked(Island.Map + (int)s.sinceStart));
            clock = s.sinceStart;
            sinceRaid = s.sinceRaid;
            tribes = s.strangers;
            Colours();
            foreach (var t in tribes)
            {
                // (An older save knows fewer kinds of goods: no fish, and food had its number.)
                Array.Resize(ref t.stores, Village.Kinds);
                if (s.version < 2 && t.favour.good == (int)Good.Fish) t.favour.good = (int)Good.Food;
                // (One that was still on the water sets sail again.)
                if (t.Standing == Standing.Sailing) t.standing = (int)Standing.AtSea;
                if (t.Standing == Standing.AtSea) continue;
                if (t.Standing == Standing.Left || t.Standing == Standing.JoinedYou) { t.face = Face(t.entry.design, t.Colour, t.entry.hut); continue; }
                Settle(t, t.spots.Count > 0 ? t.spots.Count : t.people);
                PutRaft(t, 1f);
                t.village.LightFire();
                foreach (var h in t.huts) t.models.Add(PutHut(t, h));
                for (int i = 0; i < t.village.members.Count && i < t.spots.Count; i++)                {
                    var m = t.village.members[i];
                    m.transform.position = m.goal = t.spots[i];
                    if (i < t.healths.Count) m.health = t.healths[i];
                    if (i < t.growns.Count && t.growns[i] < 1f) m.Grow(t.growns[i]);
                }
                if (t.resting > 0f) t.village.Chief.Rest(t.resting);
                if (t.Standing == Standing.Settling) { t.standing = (int)Standing.Stranger; t.wait = 20f; }
                if (t.favour.Ask != Ask.None) StartFavour(t);
                if (t.feast != 0) SetOff(t);
            }
        }
    }
}

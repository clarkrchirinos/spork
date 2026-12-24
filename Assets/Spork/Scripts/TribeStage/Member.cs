using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using UnityEngine;

namespace Spork.TribeStage
{
    /// One member of a tribe: it goes about its job, and walks where it is sent. A member that was sent somewhere stays
    /// there a little while and then goes back to its job; the chief has no job and stays.
    public partial class Member : MonoBehaviour
    {
        /// (Only a chief limps and heals. Away: a stranger on a trip to your village.)
        public enum State { Working, Ordered, Fighting, Limping, Healing, Dead, Away }
        /// How far it is with a piece of work: on the way there, at it, or bringing home what it got.
        public enum Task { None, Going, Doing, Carrying }

        public Village village;
        public bool chief;
        public Job job;
        public State state;
        public CreatureBody body;
        public CreatureStats stats;
        public FarBody far;
        public float size = 1f;
        /// A number of its own, so they don't all do the same thing at the same moment.
        public int seed;
        public Vector3 velocity;

        public Task task;
        public Worksite site;
        /// What it carries, and how much.
        public Good carrying;
        public int load;
        /// The hides rolled up with the meat it carries.
        public int hides;
        public JobWear wear;
        /// A chief's (null for the others).
        public Transform headdress;
        /// The clothes of its tribe (null: it has none).
        public Transform dress;

        /// Puts on the clothes of the village it belongs to.
        public void Dress()
        {
            if (dress != null) CellAssets.Kill(dress.gameObject);
            dress = TribeDress.Put(body, village.Style, village.Colour);
        }
        /// On a raft: it stands where it is put.
        public bool aboard;
        /// Lost: it stays where it is, unless somebody leads it.
        public bool lost;
        /// Hatched not long ago: 0 just out of the egg, 1 grown up.
        public float grown = 1f;
        /// A wild creature that was caught. It is away for a while, then another one comes.
        public bool Gone;
        public float goneFor;
        /// Held by a hunter: it can't walk on for this long.
        float hold;
        float struck;
        int tries;
        /// Meat of something it hit from far off, still to be picked up.
        Transform fetch;
        float fullSize, workClock, chase, nextLook;

        /// Where it is going, the corners on the way there, and which one is next.
        public Vector3 goal;
        public readonly List<Vector3> way = new List<Vector3>();
        int corner;
        /// It has somewhere to go but no way yet (the game finds a few each step).
        public bool WantsWay { get; private set; }
        public bool Walking => WantsWay || corner < way.Count;

        float clock, restUntil, stuck;
        int trips, stuckTimes;
        WayFinder finder;
        Island island;

        /// A chief is this much bigger than the others.
        public const float ChiefSize = 1.18f;
        /// How long a member stays where it was sent, how fast it strolls about its job, and how close counts as there.
        public const float StayTime = 6f, StrollPace = 0.5f, ArriveGap = 0.35f, CornerGap = 1.1f;
        /// Not getting on for this long: it looks for a new way. After a few times it makes do with where it is.
        const float StuckTime = 1.2f;
        const int StuckLimit = 4;
        /// How steep the ground may be in one little step. (The way itself is never steeper than a creature can climb, but
        /// the ground between two of its points can be, just a little.)
        const float StepClimb = 2f;

        public Vector3 Position => transform.position;
        public float Radius => Mathf.Max(0.3f, Mathf.Max(body.Skin.MaxWidth, body.Skin.Length * 0.3f) * size);
        public float Height => body.Height * size;
        public float Speed => stats.speed * Mathf.Lerp(1f, size, 0.3f);
        public Vector3 Middle => Position + Vector3.up * Height * 0.55f;

        public void Init(Village v, CreatureDesign design, float s, int number)
        {
            village = v;
            size = s;
            seed = number * 7919 + 13;
            fullSize = s;
            finder = v.finder;
            island = v.island;
            body = gameObject.AddComponent<CreatureBody>();
            CellAssets.shareTints = true;
            try { body.Build(design); }
            finally { CellAssets.shareTints = false; }
            stats = CreatureStats.From(design);
            far = gameObject.AddComponent<FarBody>();
            far.Init(body);
            wear = gameObject.AddComponent<JobWear>();
            wear.Init(this);
            body.groundAt = p => finder.GroundY(p.x, p.z);
            transform.localScale = Vector3.one * size;
            goal = transform.position;
            clock = number * 0.61f;
            restUntil = clock + number * 0.37f % 3f;
        }

        /// Onto a raft, or off it.
        public void Board(bool on)
        {
            aboard = on;
            Stop();
            velocity = Vector3.zero;
            body.groundAt = on ? null : p => finder.GroundY(p.x, p.z);
        }

        /// It got lost here.
        public void Lost(Vector3 where)
        {
            Leave();
            Stop();
            lost = true;
            state = State.Ordered;
            transform.position = goal = where;
        }

        /// It isn't lost any more, and goes about its job again.
        public void Found()
        {
            lost = false;
            state = State.Working;
            restUntil = clock + 1f;
        }

        /// The job it gets at the hut it was sent to (null: none).
        public Job? becoming;

        /// Off to a hut for work, to get its job there.
        public void FetchJob(Vector3 door, Job to)
        {
            Order(door);
            becoming = to;
        }

        /// The player sends it somewhere.
        public void Order(Vector3 to)
        {
            Leave();
            foe = null;
            assault = null;
            state = State.Ordered;
            restUntil = float.MaxValue;
            GoTo(to);
        }

        /// The player sends it to do some work once; then it goes back to its job.
        public void OrderWork(Worksite s, Vector3 spot)
        {
            Begin(s, spot);
            foe = null;
            assault = null;
            state = State.Ordered;
        }

        /// It got another job: it leaves what its old job had it do (unless you sent it).
        public void NewJob()
        {
            wear.Carry(null);
            if (load > 0) wear.Carry(carrying);
            if (state != State.Working || task == Task.Carrying) return;
            Leave();
            Stop();
            restUntil = clock + 0.3f;
        }

        // ---------- Work ----------

        /// Its strength and speed: half when there is nothing to eat.
        float Pace => village.Hungry ? 0.5f : 1f;
        const float WorkWalk = 0.8f, StrikeTime = 0.9f, ChaseTime = 45f;
        public const float YoungSize = 0.5f, GrowTime = 60f;

        void Begin(Worksite s, Vector3 spot)
        {
            Leave();
            site = s;
            if (s.work != Work.Build && s.work != Work.Hunt && s.work != Work.Help) s.taken = this;
            task = Task.Going;
            tries = 0;
            workClock = chase = 0f;
            GoTo(spot);
        }

        /// Stops what it was working at. (What it carries it keeps, and brings home later.)
        public void Leave()
        {
            becoming = null;
            if (trip == Trip.Visit) { trip = Trip.None; returning = false; }
            var was = site;
            if (site != null && site.taken == this) site.taken = null;
            site = null;
            task = Task.None;
            body.armReach = 0f;
            DropFetch();
            if (was == null || was.work != Work.Bring) return;
            wear.Carry(load > 0 ? carrying : (Good?)null);
            if (!was.done) village.game.strangers.Dropped(was);
        }

        void DropFetch()
        {
            if (fetch != null) CellAssets.Kill(fetch.gameObject);
            fetch = null;
        }

        /// Can't get there or can't catch it: nobody tries that one again for a while.
        void GiveUp()
        {
            if (site != null) site.skipUntil = village.game.sites.clock + 60f;
            Finish();
        }

        void Finish()
        {
            Leave();
            state = State.Working;
            restUntil = clock + 0.5f + Mathf.Repeat(seed * 0.37f + trips++ * 0.7f, 1.2f);
        }

        void PutDown()
        {
            village.Put(carrying, load);
            if (hides > 0) village.Put(Good.Hide, hides);
            load = hides = 0;
        }

        void BringHome()
        {
            task = Task.Carrying;
            tries = 0;
            crowd = 0f;
            GoTo(village.StoreSpot(this));
        }

        float crowd;
        /// It is near enough to the goods to reach them, but for a while others have been in the way of its spot.
        bool Crowded(Village home, float dt) => Flat(Position, home.StoreAt) < home.StoreReach + Radius && (crowd += dt) > 1f;

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        public void Face(Vector3 at, float dt)
        {
            var d = at - Position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 300f * dt);
        }

        void StepTask(float dt)
        {
            if (task == Task.Carrying)
            {
                if (Walking)
                {
                    if (!Crowded(village, dt)) return;
                    Stop();
                }
                if (Flat(Position, village.StoreAt) > village.StoreReach + Radius && ++tries < 4) { GoTo(village.StoreSpot(this)); return; }
                PutDown();
                wear.Carry(null);
                Finish();
                return;
            }
            if (fetch != null)
            {
                if (Walking) return;
                if (Flat(Position, fetch.position) > Radius + 2.5f && ++tries < 4) { GoTo(fetch.position); return; }
                Got(village.Carries(site));
                return;
            }
            if (!site.Ready(village.game.sites.clock)) { Finish(); return; }
            if (site.work == Work.Hunt) { StepHunt(dt); return; }
            if (site.work == Work.Lead) { StepLead(dt); return; }
            if (Walking) return;
            if (task == Task.Going)
            {
                if (Flat(Position, site.at) < site.radius + Radius + 2.4f) task = Task.Doing;
                else if (++tries < 4 && village.game.sites.Spot(site, this, out var spot)) GoTo(spot);
                else GiveUp();
                return;
            }
            if (site.work == Work.Bring) { village.game.strangers.Arrived(site); Finish(); return; }
            Face(site.at, dt);
            Swing(dt);
            if (village == village.game.home) village.game.sounds.Working(site);
            if (site.work == Work.Help)
            {
                if (village.game.strangers.Raise(site.tribe, dt * Pace)) Finish();
                return;
            }
            if (site.work == Work.Build)
            {
                if (village.game.buildings.Raise(site.building, dt * Pace)) { village.Finished(site.building); Finish(); }
                return;
            }
            if (site.work == Work.Think)
            {
                if (site.stone.Tinker(dt * Pace, this)) Finish();
                return;
            }
            workClock += dt * Pace;
            if (workClock >= site.Time * village.Slow(site)) Got(village.game.sites.Take(site, village.Carries(site) - (load > 0 && carrying == site.Gives ? load : 0)));
        }

        /// To somebody who is lost, and then home with it; it waits if that one can't keep up.
        void StepLead(float dt)
        {
            var other = site.prey;
            if (Walking) return;
            if (task == Task.Going)
            {
                if (Flat(Position, other.Position) < Radius + other.Radius + 2.6f) { task = Task.Doing; tries = 0; }
                else if (++tries < 4 && village.game.sites.Spot(site, this, out var spot)) { GoTo(spot); return; }
                else { GiveUp(); return; }
            }
            var to = site.tribe.at;
            if (Flat(Position, to) < 12f)
            {
                Face(other.Position, dt);
                if (Flat(other.Position, to) > 15f) return;
                village.game.strangers.LedHome(site.tribe);
                Finish();
                return;
            }
            if (++tries < 5 && finder.Snap(to + (Position - to).normalized * 5f, 8f, out var near)) GoTo(near);
            else GiveUp();
        }

        bool WaitsForLost => site != null && site.work == Work.Lead && task == Task.Doing && Flat(Position, site.prey.Position) > 9f;

        /// Arms or mouth busy at the work.
        void Swing(float dt)
        {
            body.armReach = 0.5f + 0.5f * Mathf.Sin(clock * 7f);
            if (Mathf.Repeat(clock, 0.8f) < dt) body.MouthVisual?.Act(clock);
        }

        void Got(int much)
        {
            var good = site.Gives;
            // (Still holding something else from before: that counts as brought.)
            if (load > 0 && carrying != good) PutDown();
            carrying = good;
            load += much;
            hides += village.Hides(site);
            body.armReach = 0f;
            DropFetch();
            if (site.taken == this) site.taken = null;
            var done = site;
            site = null;
            if (load <= 0) { Finish(); return; }
            wear.Carry(good);
            // Room for more (one tree or bush doesn't fill a basket): on to the next one close by, or one nearer to home.
            if (done.work == Work.Fruit && load < village.Carries(done))
            {
                var more = village.game.sites.Like(done, this, out var spot) ?? village.game.sites.Nearest(Work.Fruit, this, out spot);
                if (more != null) { Begin(more, spot); return; }
            }
            BringHome();
        }

        void StepHunt(float dt)
        {
            var prey = site.prey;
            bool sling = village.Uses(Idea.Slings);
            float gap = Flat(Position, prey.Position), close = Radius + prey.Radius + 0.8f, reach = sling ? Mathf.Max(close, SlingReach) : close;
            chase += dt;
            if (chase > ChaseTime) { GiveUp(); return; }
            if (gap > close) prey.Notice(this, gap);
            if (gap < reach)
            {
                task = Task.Doing;
                Stop();
                prey.hold = 1.2f;
                Face(prey.Position, dt);
                Swing(dt);
                workClock += dt * Pace;
                if (workClock < StrikeTime) return;
                workClock = 0f;
                if (gap > close) village.Throw(Middle, prey.Middle);
                if (!prey.Struck(village.Uses(Idea.Spears) ? SpearHit : 1f)) { if (gap <= close) prey.HitBack(this); return; }
                if (gap <= close) { Got(village.Carries(site)); return; }
                // Hit from far off: it has to go and get the meat.
                fetch = new GameObject(TribeDiet.Meat ? "meat" : "hide").transform;
                fetch.SetParent(village.transform, false);
                fetch.position = new Vector3(prey.Position.x, finder.GroundY(prey.Position.x, prey.Position.z), prey.Position.z);
                if (TribeDiet.Meat) ThinkingStone.MeatModel(fetch);
                else Village.Piece(fetch, "heap", JobWear.GoodMesh(Good.Hide, 1), CellAssets.part, JobWear.GoodColor(Good.Hide));
                tries = 0;
                GoTo(fetch.position);
                return;
            }
            task = Task.Going;
            if (clock < nextLook || WantsWay || Walking && Flat(goal, prey.Position) < 2.5f) return;
            nextLook = clock + 1f;
            if (finder.Snap(prey.Position, 4f, out var to)) GoTo(to);
        }

        void Stop()
        {
            way.Clear();
            corner = 0;
            WantsWay = false;
        }

        /// How much harder a hit with a spear is, and from how far off a sling hits.
        public const float SpearHit = 1.5f, SlingReach = 8f;

        /// Hit by a hunter, this hard. True if that was the last it could take.
        bool Struck(float hard)
        {
            struck += hard;
            if (struck < 2 + Mathf.RoundToInt(size)) return false;
            GoAway();
            return true;
        }

        /// It is caught or beaten; another one comes to its nest after a while.
        public void GoAway()
        {
            Leave();
            foe = null;
            state = State.Working;
            Gone = true;
            goneFor = Worksites.PreyBack;
            gameObject.SetActive(false);
        }

        /// Another one comes to where the herd is.
        public void Return()
        {
            Gone = false;
            struck = 0f;
            hold = 0f;
            health = 1f;
            Stop();
            transform.position = goal = village.at;
            gameObject.SetActive(true);
        }

        /// How big it is now (young ones start small).
        public void Grow(float to)
        {
            grown = Mathf.Clamp01(to);
            size = fullSize * Mathf.Lerp(YoungSize, 1f, grown);
            transform.localScale = Vector3.one * size;
        }

        public void GoTo(Vector3 to)
        {
            stuckTimes = 0;
            goal = to;
            way.Clear();
            corner = 0;
            WantsWay = true;
        }

        /// Finds the way it wants. If there is none it stays where it is.
        public void FindWay()
        {
            WantsWay = false;
            corner = 0;
            stuck = 0f;
            finder.Find(Position, goal, way);
        }

        /// One moment: what to do next, a step on the way, and the body moving with it. Seen: is it in view? (Nobody sees the
        /// legs of one that isn't.)
        public void Step(float dt, bool seen)
        {
            clock += dt;
            if (aboard)
            {
                body.walk = 0f;
                if (!seen) return;
                body.Tick(dt, 0f);
                if (far.Near) body.Animate(clock);
                else far.Pose();
                return;
            }
            hold -= dt;
            fleeing -= dt;
            if (state == State.Dead) return;
            StepHealth(dt);
            if (state == State.Fighting) StepFight(dt);
            else if (Beaten) StepBeaten(dt);
            else if (state == State.Away) StepTrip(dt);
            else if (InParty) StepParty(dt);
            else if (task != Task.None) StepTask(dt);
            else if (!Walking) StepIdle(dt);
            if (state == State.Dead) return;
            StepWalk(dt);
            Dance();
            float speed = Mathf.Max(slide, new Vector2(velocity.x, velocity.z).magnitude);
            slide = 0f;
            body.walk = Mathf.Clamp01(speed / Mathf.Max(0.1f, Speed));
            if (body.walk < 0.03f) body.walk = 0f;
            if (!seen) return;
            body.Tick(dt, speed / size);
            if (far.Near) body.Animate(clock);
            else far.Pose();
        }

        /// Is it dancing by the fire? (At night, once that has been thought of, and when you click the fire.)
        public bool Dancing => body.move == 2 || body.move == CreatureBody.Together;
        bool InParty => Mine && Game.party.Has(this);

        void Dance()
        {
            if (InParty)
            {
                // All in step.
                bool now = InRing && Game.party.Danced > 0f;
                body.move = now ? CreatureBody.Together : 0;
                if (now) { body.moveTime = Game.party.Beat; body.dance = Game.party.DanceOf(this); body.carried = Game.party.Circling != 0; }
                return;
            }
            if (body.move == CreatureBody.Together) body.move = 0;
            bool still = task == Task.None && !Walking && velocity == Vector3.zero;
            bool on = still && (Mine && village.Night && village.Knows(Idea.FireDance) && job != Job.Guard && state == State.Working && Flat(Position, village.at) < 11f
                || (state == State.Working || state == State.Away || chief && state == State.Ordered) && Game != null && Game.strangers.Dances(this));
            if (on == Dancing) return;
            body.move = on ? 2 : 0;
            body.moveTime = seed % 10 * 0.07f;
        }

        void StepIdle(float dt)
        {
            if (lost) return;
            // While there is a feast everybody but the guards is there. (Whoever you sent somewhere comes when it is done.)
            if (Mine && Game.strangers.Hosting && !Game.strangers.Trap && job != Job.Guard && !becoming.HasValue && (state == State.Working || chief && Flat(Position, Game.strangers.FeastAt) < Strangers.CallWithin))
            {
                StepHost(dt);
                return;
            }
            if (state == State.Ordered)
            {
                if (becoming is Job now)
                {
                    becoming = null;
                    village.GiveJob(this, now);
                    state = State.Working;
                    restUntil = clock + 0.4f;
                    village.game.look.puffs.Burst(Middle, 0.4f, 9, 1.6f, 0.6f, 0.25f, new Color(1f, 0.9f, 0.6f, 0.9f));
                    return;
                }
                // (Your chief stays where you sent it; theirs strolls about like the others.)
                if (chief && village.game != null) return;
                if (restUntil == float.MaxValue) { restUntil = clock + StayTime; return; }
                if (clock < restUntil) return;
                state = State.Working;
            }
            else if (clock < restUntil)
            {
                if (village.Night && job != Job.Guard) Face(village.at, dt);
                return;
            }
            if (load > 0) { BringHome(); return; }
            if (village.NextWork(this, out var next, out var spot)) { Begin(next, spot); return; }
            restUntil = clock + 1.5f + Mathf.Repeat(seed * 0.37f + trips * 1.7f, 4f);
            if (village.Night && job != Job.Guard)
            {
                // Its own place by the fire.
                restUntil = clock + 2f;
                if (village.Seat(this, out var seat) && Flat(seat, Position) > 1.5f) GoTo(seat);
                return;
            }
            if (village.Errand(this, trips++, out var to)) GoTo(to);
        }

        static readonly float[] SideTurns = { 0f, 45f, -45f, 85f, -85f };

        void StepWalk(float dt)
        {
            // (A blow shoves it a little.)
            if (knock.sqrMagnitude > 0.04f) transform.position = StepTo(Position, Position + knock * dt);
            var from = Position;
            var wish = Vector3.zero;
            if (!WantsWay && corner < way.Count && hold <= 0f && !WaitsForLost)
            {
                var d = way[corner] - from;
                d.y = 0f;
                bool last = corner == way.Count - 1;
                if (d.magnitude < (last ? ArriveGap : CornerGap)) { corner++; stuck = 0f; }
                // (Slowing down for the last bit, so it doesn't run past.)
                else wish = d.normalized * Mathf.Min(Speed * Pace * village.PathPace(from) * Haste, last ? d.magnitude * 3f + 0.4f : 99f);
            }
            velocity = Vector3.Lerp(velocity, wish, 1f - Mathf.Exp(-7f * dt));
            if (wish == Vector3.zero && velocity.sqrMagnitude < 0.01f) velocity = Vector3.zero;
            if (velocity == Vector3.zero) return;
            var step = velocity * dt;
            var pos = from;
            foreach (float turn in SideTurns)
            {
                var side = Quaternion.Euler(0f, turn, 0f) * step;
                pos = StepTo(from, from + side);
                if (new Vector2(pos.x - from.x, pos.z - from.z).sqrMagnitude > step.sqrMagnitude * 0.2f || wish == Vector3.zero) break;
            }
            transform.position = pos;
            if (wish == Vector3.zero) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(wish), 420f * dt);
            // Is it getting nearer? If not for a while, something is in the way.
            float gain = Vector3.Dot(new Vector3(pos.x - from.x, 0f, pos.z - from.z), wish.normalized);
            stuck = gain > wish.magnitude * dt * 0.25f ? Mathf.Max(0f, stuck - dt) : stuck + dt;
            if (stuck < StuckTime) return;
            stuck = 0f;
            if (++stuckTimes < StuckLimit) { way.Clear(); WantsWay = true; }
            else { way.Clear(); corner = 0; }
        }

        /// One little step: out of trunks and rocks, never into deep water, through a wall or up a cliff.
        Vector3 StepTo(Vector3 from, Vector3 to)
        {
            if (finder.CrossesWall(from, to)) return from;
            if (!finder.OnBridge(to.x, to.z, out _))
            {
                // (As if in the air above the ground: only the trunks and rocks and the water count here.)
                to = island.Move(new Vector3(from.x, 1000f, from.z), new Vector3(to.x, from.y, to.z), Radius * 0.6f, true);
            }
            to.y = finder.GroundY(to.x, to.z);
            float run = new Vector2(to.x - from.x, to.z - from.z).magnitude;
            return to.y - from.y > run * StepClimb + 0.02f ? from : to;
        }

        /// Pushed aside a little (by somebody walking into it).
        public void Nudge(Vector3 by)
        {
            var to = StepTo(Position, Position + by);
            transform.position = to;
        }
    }
}

using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// Somebody of a camp who loves guns: sits about, sees and hears you, shouts and shoots, runs away when it is hurt or alone,
    /// and tips over and is gone when it is beaten.
    public class Soldier : MonoBehaviour, IHittable
    {
        public enum Mood { Calm, Look, Fight, Flee, Down, Gone }

        public const float SeeFar = 36f, SeeFight = 60f, CalmPace = 1.2f, LookPace = 2f, FightPace = 3f, FleePace = 4.6f, ShoutFor = 1.1f, Leash = 42f, DownFor = 2.2f, GunSize = 1.7f;

        public WarStageGame game;
        public Camp camp;
        public Mood mood;
        public CreatureBody body;
        public FarBody far;
        public GunBody gun;
        public GunNumbers n;
        /// The one with the crown: stronger, and it doesn't run.
        public bool leader;
        public float health, most;
        public Vector3 at, home;
        public float yaw, tall, wide;
        /// How far it has noticed you (1: it has seen you); does it see you now, and since when not.
        public float notice, unseen = 99f;
        public bool sees;
        /// Where it thinks you are.
        public Vector3 where;
        /// Shots since it saw you, and all of them; how many hit.
        public int shots, fired, struck;
        /// Until it has done shouting, and until its next shot.
        public float shout, wait;
        public float since;
        public bool Standing => mood < Mood.Down;
        public bool Fighting => mood == Mood.Fight;
        /// It has let a shot off, or is about to.
        public bool Shooting => Fighting && shout <= 0f && firing > 0f;
        float firing, look, clock, reload, spotIn, ducked, speed, hurt = 9f, puffed;
        int left, burst;
        Transform mark, ask, call;
        Vector3 goal;
        bool going;
        readonly List<Vector3> way = new List<Vector3>();
        Vector3 wayTo;
        float stuck;

        // ---------- Making it ----------

        static readonly Color MarkColour = new Color(1.6f, 1.15f, 0.25f), CallColour = new Color(1.9f, 0.55f, 0.15f);

        public void Init(WarStageGame g, Camp c, GunType type, Vector3 place, bool crown)
        {
            game = g;
            camp = c;
            leader = crown;
            at = home = goal = place;
            var looks = g.data.war.raiders;
            Color colour = g.RaiderColour;
            body = gameObject.AddComponent<CreatureBody>();
            CellAssets.shareTints = true;
            try { body.Build(looks.design); }
            finally { CellAssets.shareTints = false; }
            far = gameObject.AddComponent<FarBody>();
            far.Init(body);
            TribeDress.Put(body, looks.hut, colour);
            if (crown) Headdress.Put(body, colour, looks.hut);
            float size = Mathf.Clamp(1.6f / Mathf.Max(0.2f, body.Height), 0.7f, 1.5f) * (crown ? 1.12f : 1f);
            transform.localScale = Vector3.one * size;
            tall = body.Height * size;
            wide = Mathf.Clamp(body.Radius * size * 0.8f, 0.38f, 0.8f);
            body.groundAt = q => Island.Height(q.x, q.z);

            // The gun is strapped to its shoulder, whatever its shape.
            var on = body.Surface(0.62f, 62f, out var up);
            var strap = new GameObject("strap").transform;
            strap.SetParent(body.Torso, false);
            strap.localPosition = on + up * 0.02f;
            gun = new GameObject("gun").AddComponent<GunBody>();
            gun.transform.SetParent(strap, false);
            gun.transform.localScale = Vector3.one * (GunSize / size);
            var d = GunDesign.Ready(type, colour);
            gun.Build(d);
            n = d.Numbers();
            left = n.shots;
            Village.Piece(strap, "hide", MeshKit.Cached("soldier cushion", b => MeshKit.Sphere(b, MeshKit.TRS(Vector3.zero, Vector3.zero, new Vector3(0.11f, 0.09f, 0.17f)), 16, 8)), CellAssets.part, new Color(0.72f, 0.52f, 0.36f));
            mark = new GameObject("mark").transform;
            mark.SetParent(transform.parent, false);
            ask = Sign("ask", MarkColour, b =>
            {
                StrangerHuts.Bent(b, 18, 0.035f, t => new Vector3(-Mathf.Cos(t * 4.1f) * 0.115f, 0.33f + Mathf.Sin(t * 4.1f) * 0.115f, 0f));
                StrangerHuts.Stick(b, new Vector3(0f, 0.2f, 0f), new Vector3(0f, 0.11f, 0f), 0.035f, 0.035f);
                MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.02f, 0f), Vector3.zero, Vector3.one * 0.042f), 12, 8);
            });
            call = Sign("call", CallColour, b =>
            {
                StrangerHuts.Stick(b, new Vector3(0f, 0.12f, 0f), new Vector3(0f, 0.46f, 0f), 0.03f, 0.055f);
                MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0.02f, 0f), Vector3.zero, Vector3.one * 0.05f), 12, 8);
            });
            most = health = crown ? 150f : 100f;
            clock = Random.value * 20f;
            look = Random.value * 0.2f;
            yaw = Random.value * 360f;
            Show(0f);
        }

        Transform Sign(string name, Color c, System.Action<MeshKit.Builder> build)
        {
            Village.Piece(mark, name, MeshKit.Cached("soldier " + name, build), CellAssets.glow, c);
            var t = mark.GetChild(mark.childCount - 1);
            t.gameObject.SetActive(false);
            return t;
        }

        // ---------- Where things are ----------

        public Vector3 Eye => at + Vector3.up * (tall * Mathf.Lerp(0.88f, 0.55f, ducked));
        public Vector3 Middle => at + Vector3.up * (tall * Mathf.Lerp(0.6f, 0.4f, ducked));
        public float Away => Flat(game.player.transform.position - at).magnitude;
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        public bool Crossed(Vector3 a, Vector3 b, out Vector3 where)
        {
            where = b;
            if (!Standing) return false;
            float top = tall * Mathf.Lerp(1f, 0.65f, ducked);
            var on = new Vector3(at.x, Mathf.Clamp(b.y, at.y + 0.1f, at.y + Mathf.Max(0.2f, top - wide * 0.4f)), at.z);
            return (b - on).sqrMagnitude < wide * wide;
        }

        public bool Hit(float damage, Vector3 from, Vector3 hitAt)
        {
            if (!Standing) return false;
            health -= damage;
            hurt = 0f;
            // (No blood: a puff of dust out of its clothes.)
            game.look.puffs.Burst(hitAt, 0.08f, 6, 1.3f, 0.5f, 0.16f, new Color(0.95f, 0.88f, 0.75f, 0.6f), 2f);
            if (health <= 0f) { Fall(); return true; }
            where = from;
            if (mood != Mood.Flee) Alarm(from);
            if (Afraid) Run();
            return true;
        }

        /// Badly hurt, or hurt and nearly alone.
        bool Afraid => !leader && (health < most * 0.35f || health < most * 0.7f && camp.Up <= 1);

        void Fall()
        {
            Set(Mood.Down);
            foreach (var e in body.eyes) e.shut = 1f;
            game.look.puffs.Burst(at + Vector3.up * 0.2f, 0.5f, 10, 1.2f, 0.7f, 0.3f, LandLook.Dust(at, 0.6f), 2f);
        }

        public void Run()
        {
            if (!Standing || mood == Mood.Flee) return;
            Set(Mood.Flee);
            camp.camps.News("One of them runs away!");
            going = false;
            // Away from you, to where one can get on foot.
            var off = Flat(at - game.player.transform.position).normalized;
            float best = float.MinValue;
            for (int i = 0; i < 16; i++)
            {
                var p = game.Ground(at + Quaternion.Euler(0f, i * 22.5f, 0f) * off * (i % 2 == 0 ? 45f : 30f));
                if (!game.finder.Stands(p)) continue;
                float good = Flat(p - game.player.transform.position).magnitude;
                if (good > best && game.finder.Find(at, p, way)) { best = good; goal = wayTo = p; going = true; }
            }
            if (going) game.finder.Find(at, goal, way);
        }

        void Set(Mood m)
        {
            if (mood == m) return;
            mood = m;
            since = 0f;
            firing = 0f;
            if (m == Mood.Fight) { shout = ShoutFor; shots = 0; spotIn = 0f; wait = 0f; burst = 0; }
        }

        // ---------- Seeing and hearing ----------

        /// It knows where you are: it shouts, and the others near by hear that.
        public void Alarm(Vector3 from, bool told = false)
        {
            where = from;
            if (!Standing || mood == Mood.Fight || mood == Mood.Flee) return;
            Set(Mood.Fight);
            notice = 1f;
            unseen = 0f;
            if (told) { shout += 0.5f; return; }
            game.sounds?.Growl();
            foreach (var s in camp.soldiers) if (s != this && Flat(s.at - at).magnitude < 26f) s.Alarm(from, true);
        }

        /// Something over there: it goes to look.
        public void Wonder(Vector3 from)
        {
            if (mood > Mood.Look) return;
            if (mood == Mood.Calm) Set(Mood.Look); else since = Mathf.Min(since, 1f);
            // (It only knows about where.)
            var off = Random.insideUnitCircle * Mathf.Min(5f, Flat(from - at).magnitude * 0.15f);
            where = from + new Vector3(off.x, 0f, off.y);
        }

        /// How far off it can see you, the way it is now.
        public float SightRange
        {
            get
            {
                if (mood == Mood.Fight) return SeeFight;
                var p = game.player;
                var q = p.transform.position;
                float grass = LandLook.BakedGrass(q.x, q.z) * (1f - game.look.WornAt(q));
                return Mathf.Max(5f, SeeFar * Mathf.Lerp(1f, 0.5f, p.ducked) * Mathf.Lerp(1f, 0.6f, p.ducked * grass) * Mathf.Lerp(1f, 0.6f, game.day.Night));
            }
        }

        public bool CanSee()
        {
            var p = game.player;
            float away = Away;
            if (away > SightRange) return false;
            float half = mood == Mood.Fight ? 180f : mood == Mood.Look ? 75f : 60f;
            if (away > 2.2f && Vector3.Angle(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, Flat(p.transform.position - at)) > half) return false;
            return Clear(game, Eye, p.Eye) || Clear(game, Eye, p.Middle);
        }

        /// Is there nothing between these two that stops a shot?
        public static bool Clear(WarStageGame game, Vector3 a, Vector3 b)
        {
            float far = (b - a).magnitude;
            for (float t = 0.5f; t < far - 0.4f; t += 0.4f) if (WarStage.Shooting.Solid(game, Vector3.Lerp(a, b, t / far))) return false;
            return true;
        }

        // ---------- Every moment ----------

        public void Step(float dt)
        {
            if (mood == Mood.Gone) return;
            clock += dt;
            since += dt;
            hurt += dt;
            firing -= dt;
            speed = 0f;
            float away = Away;
            if (mood != Mood.Down)
            {
                Watch(dt, away);
                switch (mood)
                {
                    case Mood.Calm: Idle(dt); break;
                    case Mood.Look: Search(dt); break;
                    case Mood.Fight: Fight(dt, away); break;
                    case Mood.Flee: Flee(dt, away); break;
                }
            }
            else if (since > DownFor) { Leave(); return; }
            Show(dt);
        }

        void Watch(float dt, float away)
        {
            unseen += dt;
            look -= dt;
            if (look <= 0f) { look = 0.16f; sees = game.fallen <= 0f && CanSee(); }
            if (sees) { where = game.player.transform.position; unseen = 0f; }
            if (mood > Mood.Look) return;
            if (sees) notice += dt * Mathf.Lerp(1.6f, 0.3f, away / SightRange) * (game.player.Running ? 1.5f : 1f);
            else notice = Mathf.Max(0f, notice - dt * 0.25f);
            if (notice >= 1f) Alarm(where);
            else if (notice > 0.35f && mood == Mood.Calm) Wonder(where);
        }

        void Idle(float dt)
        {
            ducked = Mathf.MoveTowards(ducked, 0f, dt * 4f);
            spotIn -= dt;
            if (spotIn <= 0f)
            {
                // A little walk, or a look round.
                spotIn = Random.Range(4f, 11f);
                var p = game.Ground(home + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * 4f);
                if (Random.value < 0.6f && Flat(p - camp.at).magnitude > 2f && game.finder.Stands(p)) Head(p); else if (!going) turnTo = Random.value * 360f;
            }
            if (going) Go(dt, CalmPace); else yaw = Mathf.MoveTowardsAngle(yaw, turnTo, 60f * dt);
        }

        float turnTo;

        void Search(float dt)
        {
            ducked = Mathf.MoveTowards(ducked, 0f, dt * 4f);
            // First it turns to it, then it goes there, looks about and goes home.
            if (since < 1.2f) { going = false; Face(where, 200f, dt); return; }
            if (since > 16f) { Rest(); return; }
            if (Flat(where - at).magnitude > 3f && Flat(where - camp.at).magnitude < Leash) { Head(where); Go(dt, LookPace); }
            else { going = false; yaw += Mathf.Sin(since * 1.3f) * 70f * dt; }
        }

        /// Never mind.
        void Rest()
        {
            Set(Mood.Calm);
            notice = 0f;
            Head(home);
            spotIn = 9f;
            health = most;
        }

        void Fight(float dt, float away)
        {
            shout -= dt;
            if (shout > 0f) { Face(where, 300f, dt); return; }
            if (Flat(at - camp.at).magnitude > Leash + 8f || unseen > 14f)
            {
                if (camp.Quiet) camp.camps.News("They have lost you.");
                Rest();
                return;
            }
            spotIn -= dt;
            if (spotIn <= 0f) { spotIn = Random.Range(3.5f, 6f); Spot(); }
            bool far_ = going && Flat(goal - at).magnitude > 0.6f;
            if (far_) Go(dt, FightPace); else { going = false; Face(where, 220f, dt); }
            // Behind a wall it ducks while it waits.
            bool hides = !far_ && covered && (reload > 0f || wait > 0.5f);
            ducked = Mathf.MoveTowards(ducked, hides ? 1f : 0f, dt * 4f);
            if (reload > 0f) { reload -= dt; if (reload <= 0f) left = n.shots; return; }
            wait -= dt;
            if (!sees || far_ && speed > 2f || ducked > 0.4f || wait > 0f || away > n.reach * 1.6f || !camp.camps.MayShoot(this)) return;
            Shoot();
        }

        bool covered;

        /// Somewhere to shoot from: behind a low wall, or at the right distance for its gun.
        void Spot()
        {
            covered = false;
            float best = float.MaxValue, like = gun.design.type switch { GunType.Shotgun => 8f, GunType.Fast => 13f, GunType.Sniper => 28f, _ => 16f };
            var you = where + Vector3.up * 1f;
            if (unseen > 3f) { Head(where); return; }
            void Try(Vector3 p, bool wall)
            {
                float off = Flat(p - at).magnitude, to = Flat(p - where).magnitude;
                float bad = off * 0.5f + Mathf.Abs(to - like) * 0.6f - (wall ? 7f : 0f) + Random.value * 3f;
                if (to < 4f || bad >= best || !game.finder.Stands(p) || camp.soldiers.Exists(s => s != this && s.Standing && Flat((s.going ? s.goal : s.at) - p).magnitude < 1.4f) || !Clear(game, p + Vector3.up * tall * 0.8f, you)) return;
                best = bad;
                goal = p;
                covered = wall;
            }
            foreach (var w in camp.covers) Try(game.Ground(w + Flat(w - where).normalized * 1.15f), true);
            for (int i = 0; i < 6; i++)
            {
                var p = game.Ground(at + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * Random.Range(2f, 7f));
                if (Flat(p - camp.at).magnitude < Leash * 0.8f) Try(p, false);
            }
            if (best < float.MaxValue) Head(goal);
        }

        void Shoot()
        {
            var type = gun.design.type;
            var p = game.player;
            Vector3 from = gun.muzzle.position, to = p.Middle;
            float far = Mathf.Max(1f, (to - from).magnitude);
            // The first one always misses; after that it gets a little better. Whoever runs is harder to hit.
            Vector3 way = (to - from) / far, side = Vector3.Cross(Vector3.up, way).normalized;
            if (shots == 0) way = ((to + side * (Random.value < 0.5f ? -1f : 1f) * Random.Range(1.1f, 1.7f) + Vector3.up * Random.Range(0f, 0.6f)) - from).normalized;
            else
            {
                float stray = Mathf.Max(4.6f, 6.6f - 0.2f * shots) + 3f * Mathf.Clamp01(p.Speed / p.TopSpeed);
                var off = Random.insideUnitCircle * stray;
                way = Quaternion.AngleAxis(off.x, Vector3.up) * Quaternion.AngleAxis(off.y, side) * way;
            }
            shots++;
            fired++;
            firing = 0.9f;
            bool hit = Reaches(from, way, Mathf.Min(far + 25f, 70f), out var end) && shots > 1;
            Flash(from, end);
            if (hit)
            {
                struck++;
                p.Hurt(type switch { GunType.Shotgun => Mathf.Lerp(16f, 5f, (far - 7f) / 12f), GunType.Fast => 4f, GunType.Sniper => 22f, _ => 9f }, at);
            }
            left--;
            burst++;
            bool on = type == GunType.Fast && burst < 4;
            if (!on) burst = 0;
            wait = on ? 0.14f : type switch { GunType.Shotgun => 2.2f, GunType.Fast => 1.8f, GunType.Sniper => 3.4f, _ => 1.3f } * Random.Range(0.85f, 1.25f);
            if (left <= 0) { reload = n.reload * 1.4f; burst = 0; }
        }

        /// Does a shot this way get to you, and where does it end?
        bool Reaches(Vector3 from, Vector3 way, float most, out Vector3 end)
        {
            var p = game.player;
            for (float t = 0.3f; t < most; t += 0.2f)
            {
                end = from + way * t;
                if (WarStage.Shooting.Solid(game, end))
                {
                    if (Island.Depth(end.x, end.z) <= 0f) game.look.puffs.Burst(end, 0.05f, 3, 1.2f, 0.5f, 0.16f, LandLook.Dust(end, 0.5f), 4f);
                    return false;
                }
                var feet = p.transform.position;
                var on = new Vector3(feet.x, Mathf.Clamp(end.y, feet.y + 0.2f, p.Eye.y - 0.1f), feet.z);
                if ((end - on).sqrMagnitude < 0.4f * 0.4f) return true;
            }
            end = from + way * most;
            return false;
        }

        void Flash(Vector3 from, Vector3 to)
        {
            var puffs = game.look.puffs;
            Vector3 way = (to - from).normalized;
            puffs.Add(from + way * 0.1f, way * 0.8f, 0.09f, 0.42f, 0.2f, new Color(1f, 0.82f, 0.4f, 1f), 0f, 1f);
            for (int i = 0; i < 3; i++) puffs.Add(from + way * (0.15f * i), way * puffs.R(0.5f, 1.3f) + Vector3.up * puffs.R(0.2f, 0.5f), puffs.R(0.5f, 0.9f), 0.1f, puffs.R(0.3f, 0.5f), new Color(0.72f, 0.7f, 0.74f, 0.3f));
            float far = Mathf.Min(40f, (to - from).magnitude);
            for (float t = 1.5f; t < far; t += 2.2f) puffs.Add(from + way * t, way * 14f, 0.07f, 0.035f, 0.014f, new Color(1f, 0.7f, 0.35f, 0.9f), 0f, 1f);
            kick = 1f;
        }

        float kick;

        void Flee(float dt, float away)
        {
            ducked = Mathf.MoveTowards(ducked, 0f, dt * 4f);
            if (going) Go(dt, FleePace);
            // Gone when you can't see it any more; in the end anyhow.
            bool seen = away < 55f && Vector3.Dot((Middle - game.player.Eye).normalized, game.player.Look * Vector3.forward) > 0.5f && Clear(game, game.player.Eye, Middle);
            if (since > 2.5f && !seen && away > 18f || !going && since > 3f || since > 16f) Leave();
        }

        void Leave()
        {
            Set(Mood.Gone);
            if (Away < 60f) game.look.puffs.Burst(at + Vector3.up * 0.3f, 0.4f, 12, 1.4f, 0.8f, 0.4f, new Color(0.96f, 0.92f, 0.85f, 0.6f));
            mark.gameObject.SetActive(false);
            gameObject.SetActive(false);
        }

        /// As it was before you came.
        public void Again()
        {
            mood = Mood.Calm;
            at = home;
            health = most;
            left = n.shots;
            notice = reload = wait = shout = firing = ducked = kick = 0f;
            unseen = hurt = 99f;
            sees = going = covered = false;
            foreach (var e in body.eyes) e.shut = 0f;
            mark.gameObject.SetActive(true);
            gameObject.SetActive(true);
            Show(0f);
        }

        // ---------- Walking ----------

        void Head(Vector3 to)
        {
            if (going && Flat(to - wayTo).magnitude < 1.2f) return;
            wayTo = goal = to;
            stuck = 0f;
            going = Flat(to - at).magnitude > 0.4f && game.finder.Find(at, to, way) && way.Count > 0;
        }

        void Face(Vector3 p, float turn, float dt)
        {
            var to = Flat(p - at);
            if (to.sqrMagnitude > 0.01f) yaw = Mathf.MoveTowardsAngle(yaw, Quaternion.LookRotation(to).eulerAngles.y, turn * dt);
        }

        void Go(float dt, float pace)
        {
            if (!going || dt <= 0f) return;
            while (way.Count > 0 && Flat(way[0] - at).magnitude < 0.35f) way.RemoveAt(0);
            if (way.Count == 0) { going = false; return; }
            Face(way[0], 320f, dt);
            var to = Flat(way[0] - at);
            var step = to.normalized * Mathf.Min(pace * dt, to.magnitude);
            // Round the others, and not through you.
            void From(Vector3 p, float room)
            {
                var d = Flat(at + step - p);
                if (d.sqrMagnitude < room * room && d.sqrMagnitude > 1e-6f) step += (d.normalized * room - d) * Mathf.Min(1f, dt * 8f);
            }
            foreach (var s in camp.soldiers) if (s != this && s.Standing) From(s.at, wide + s.wide);
            From(game.player.transform.position, wide + FirstPerson.Radius);
            var p = game.Ground(at + step);
            if (!game.finder.Stands(p)) p = game.Ground(at + to.normalized * Mathf.Min(pace * dt, to.magnitude));
            p.y = game.finder.GroundY(p.x, p.z);
            float gone = Flat(p - at).magnitude;
            speed = gone / dt;
            stuck = gone < pace * dt * 0.3f ? stuck + dt : 0f;
            at = p;
            if (stuck > 1f) going = false;
        }

        // ---------- How it looks ----------

        void Show(float dt)
        {
            float away = Away;
            float tip = mood == Mood.Down ? Mathf.SmoothStep(0f, 1f, since / 0.45f) : 0f;
            float bounce = mood == Mood.Down && since > 0.45f ? 7f * Mathf.Exp(-(since - 0.45f) * 6f) * Mathf.Abs(Mathf.Sin((since - 0.45f) * 13f)) : 0f;
            // It shrinks away at the end.
            float small = mood == Mood.Down ? 1f - Mathf.SmoothStep(0f, 1f, (since - DownFor + 0.3f) / 0.3f) : 1f;
            float full = most > 0f ? Size : 1f;
            float hop = mood == Mood.Fight && shout > ShoutFor - 0.4f && shout <= ShoutFor ? 0.35f * Mathf.Sin((ShoutFor - shout) / 0.4f * Mathf.PI) : 0f;
            transform.localScale = new Vector3(full, full * Mathf.Lerp(1f, 0.68f, ducked), full) * Mathf.Max(0.01f, small);
            transform.SetPositionAndRotation(at + Vector3.up * (hop + tip * wide * 0.55f), Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, (84f - bounce) * tip));
            body.airborne = hop > 0.02f || tip > 0.1f;
            bool knows = mood == Mood.Look || mood == Mood.Fight;
            body.lookAt = knows && tip <= 0f ? where + Vector3.up : (Vector3?)null;
            body.lean = new Vector3(hurt < 0.35f ? -14f * Mathf.Sin(hurt / 0.35f * Mathf.PI) : 0f, 0f, 0f);
            foreach (var e in body.eyes) e.wide = mood == Mood.Flee || hurt < 0.5f ? 22f : 0f;
            far.Show(away < 34f || mood == Mood.Down);
            body.Tick(dt, mood == Mood.Down ? 0f : speed / full);
            if (far.Near) body.Animate(clock); else far.Pose();

            // The gun points at you when it fights, else a little down.
            kick *= Mathf.Exp(-9f * dt);
            var fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            var aim = mood == Mood.Fight && shout < 0.5f ? (game.player.Middle - gun.transform.position).normalized : mood == Mood.Down ? transform.forward : (fwd + Vector3.down * 0.3f).normalized;
            if (Vector3.Angle(fwd, Flat(aim)) > 75f) aim = fwd;
            gun.transform.rotation = Quaternion.Slerp(gun.transform.rotation, Quaternion.LookRotation(aim, mood == Mood.Down ? transform.up : Vector3.up) * Quaternion.Euler(-9f * kick, 0f, 0f), dt > 0f ? 1f - Mathf.Exp(-14f * dt) : 1f);

            bool q = mood == Mood.Look, c = mood == Mood.Fight && since < 2.2f;
            if (ask.gameObject.activeSelf != q) ask.gameObject.SetActive(q);
            if (call.gameObject.activeSelf != c) call.gameObject.SetActive(c);
            if (!q && !c) return;
            float pop = 1f - Mathf.Exp(-since * 9f) * Mathf.Cos(since * 15f);
            mark.SetPositionAndRotation(at + Vector3.up * (tall + 0.35f + hop + (leader ? 0.35f : 0f)), Quaternion.LookRotation(Flat(at - game.cam.transform.position).normalized));
            // (Not too small from far away.)
            mark.localScale = Vector3.one * (pop * Mathf.Clamp(away / 13f, 1f, 2.6f));
        }

        float size_ = -1f;
        float Size { get { if (size_ < 0f) size_ = transform.localScale.x; return size_; } }
    }
}

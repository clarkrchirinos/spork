using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// Whose side somebody is on.
    public enum Side { Raiders, Town, Yours }

    /// How somebody fights: like most; slowly behind a big shield; with a big gun, straight on; or using its head.
    public enum Fighter { Plain, Shield, Big, Clever }

    /// Somebody who can be shot at: you, or a soldier of any side.
    public interface IFoe
    {
        Vector3 Feet { get; }
        Vector3 Eye { get; }
        Vector3 Middle { get; }
        float Wide { get; }
        /// It is on its feet and can fight.
        bool Able { get; }
        /// How fast it moves (0 to 1), and how far it ducks.
        float Haste { get; }
        float Low { get; }
        void Hurt(float damage, Vector3 from);
    }

    /// Somebody of a camp who loves guns: sits about, sees and hears you, shouts and shoots, runs away when it is hurt or alone,
    /// and tips over and is gone when it is beaten. (The guards of the town and your own squad are soldiers too, on their own side.)
    public class Soldier : MonoBehaviour, IHittable, IFoe
    {
        public enum Mood { Calm, Look, Fight, Flee, Down, Gone }

        public const float SeeFar = 36f, SeeFight = 60f, CalmPace = 1.2f, LookPace = 2f, FightPace = 3f, FleePace = 4.6f, ShoutFor = 1.1f, DownFor = 2.2f, GunSize = 1.7f;

        public WarStageGame game;
        public Camp camp;
        public Side Side => camp.side;
        /// Whom it fights (the last one it saw).
        public IFoe foe;
        /// Only for your squad: its name, and where it should be now.
        public string called = "";
        public Vector3? post;
        /// Hurt so badly that it limps home (your squad).
        public bool limping;
        /// It stands on the boat, this high.
        public float? deck;
        /// It stands on a tower and stays there.
        public bool perch;
        /// It is just coming out of a hut.
        public bool indoors;
        /// It goes round behind you, on this side (0: it doesn't).
        public int flank;
        /// The shield before it, and how long it still hangs down.
        Transform shield;
        public float lowered;
        float dropped, nose;
        /// How far it has got with loading its big gun (seconds), just before a shot.
        public float charge;
        Transform glow;
        public const float ChargeFor = 1f, BigHurts = 50f, ShieldHalf = 62f, KnockFrom = 45f;
        public Fighter Kind => perch ? Fighter.Plain : camp.fights;
        /// Its gun is put away.
        public bool gunAway;
        CreatureDesign looks;
        int style;
        Color colour;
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

        public void Init(WarStageGame g, Camp c, GunType type, Vector3 place, bool crown) => Init(g, c, GunDesign.Ready(type, c.colour), place, crown);

        public void Init(WarStageGame g, Camp c, GunDesign with, Vector3 place, bool crown)
        {
            game = g;
            camp = c;
            leader = crown;
            at = home = goal = place;
            (looks, style, colour) = (c.looks, c.style, c.colour);
            body = gameObject.AddComponent<CreatureBody>();
            CellAssets.shareTints = true;
            try { body.Build(looks); }
            finally { CellAssets.shareTints = false; }
            far = gameObject.AddComponent<FarBody>();
            far.Init(body);
            TribeDress.Put(body, style, colour);
            if (crown) Headdress.Put(body, colour, style);
            // (Your squad is a little smaller than you, so you can see past it.)
            float size = Mathf.Clamp((c.side == Side.Yours ? 1.3f : 1.6f) / Mathf.Max(0.2f, body.Height), 0.6f, 1.5f) * (crown ? 1.12f : 1f) * (c.fights == Fighter.Big ? 1.14f : 1f);
            transform.localScale = Vector3.one * size;
            tall = body.Height * size;
            wide = Mathf.Clamp(body.Radius * size * 0.8f, 0.38f, 0.8f);
            // (How far its head sticks out in front.)
            foreach (var r in GetComponentsInChildren<Renderer>()) if (r.enabled) nose = Mathf.Max(nose, r.bounds.max.z - transform.position.z);
            body.groundAt = q => deck ?? Island.Height(q.x, q.z);

            // The gun is strapped to its shoulder, whatever its shape.
            var on = body.Surface(0.62f, 62f, out var up);
            var strap = new GameObject("strap").transform;
            strap.SetParent(body.Torso, false);
            strap.localPosition = on + up * 0.02f;
            gun = new GameObject("gun").AddComponent<GunBody>();
            gun.transform.SetParent(strap, false);
            gun.transform.localScale = Vector3.one * (GunSize / size);
            if (c.spears) Spear(); else Give(with);
            if (Kind == Fighter.Big) gun.transform.localScale *= 1.55f;
            if (Kind == Fighter.Shield) Shield(size);
            if (perch) deck = place.y;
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
            most = health = (crown ? 150f : c.spears ? 80f : Kind == Fighter.Big ? 120f : 100f) * (c.side == Side.Yours ? Tough.SquadHealth : Tough.Health(c.from));
            clock = Random.value * 20f;
            look = Random.value * 0.2f;
            yaw = Random.value * 360f;
            Show(0f);
        }

        /// A long stick with a stone tip.
        void Spear() => SpearModel(gun.transform, colour);

        public static void SpearModel(Transform t, Color colour)
        {
            Camps.Part(t, "spear stick", StrangerHuts.Pole, b => StrangerHuts.Stick(b, new Vector3(0f, 0f, -0.5f), new Vector3(0f, 0f, 0.84f), 0.03f, 0.023f));
            Camps.Part(t, "spear stones", new Color(0.86f, 0.88f, 0.95f), b => { MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0f, 0.8f), Vector3.zero, new Vector3(1f, 0.4f, 1f)), 4, 0.03f, 0.09f, 0.1f); MeshKit.Cone(b, MeshKit.TRS(new Vector3(0f, 0f, 0.89f), Vector3.zero, new Vector3(1f, 0.4f, 1f)), 4, 0.1f, 0.27f, 0.002f); });
            // A tassel of cloth strips below the tip.
            Camps.Part(t, "spear cloth", colour, b => { for (int i = 0; i < 4; i++) { var q = Quaternion.Euler(0f, 0f, i * 90f + 45f); StrangerHuts.Sheet(b, 2, 6, (u, v) => new Vector3(0f, 0f, 0.7f - 0.24f * v) + q * new Vector3((u - 0.5f) * 0.05f, 0.03f + 0.055f * Mathf.Sin(v * 2.6f), 0f)); } });
            Camps.Part(t, "spear cord", StrangerHuts.Thatch, b => StrangerHuts.Stick(b, new Vector3(0f, 0f, 0.7f), new Vector3(0f, 0f, 0.82f), 0.04f, 0.04f));
            Camps.Part(t, "spear painted band", colour, b => StrangerHuts.Stick(b, new Vector3(0f, 0f, 0.3f), new Vector3(0f, 0f, 0.42f), 0.033f, 0.033f));
        }

        /// A shield of planks as high as itself.
        void Shield(float size)
        {
            shield = new GameObject("shield").transform;
            shield.SetParent(transform, false);
            shield.localScale = Vector3.one / size;
            Vector3 On(float x, float y, float off) => new Vector3(x, y, off - 0.32f * x * x);
            Camps.Part(shield, "planks shield", new Color(0.62f, 0.44f, 0.31f), b => { for (int i = 0; i < 7; i++) { float x = (i - 3) * 0.205f, h = 0.74f - 0.035f * (i - 3) * (i - 3); StrangerHuts.Stick(b, On(x, -h, 0f), On(x, h, 0f), 0.112f, 0.108f); } });
            Camps.Part(shield, "shield painted band", colour, b => { foreach (float y in new[] { -0.36f, 0.36f }) StrangerHuts.Sheet(b, 14, 2, (u, v) => On((u - 0.5f) * 1.4f, y + (v - 0.5f) * 0.17f, 0.125f)); });
            Camps.Part(shield, "stones shield", new Color(0.7f, 0.68f, 0.76f), b => MeshKit.Sphere(b, MeshKit.TRS(new Vector3(0f, 0f, 0.1f), Vector3.zero, new Vector3(0.2f, 0.2f, 0.13f)), 14, 8));
        }

        /// Does its shield stop what comes from there? (Not while it reloads, or when a heavy shot has knocked it down.)
        public bool Shielded(Vector3 from) => shield != null && Standing && !limping && !gunAway && lowered <= 0f && reload <= 0f && Vector3.Angle(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, Flat(from - at)) < ShieldHalf;

        /// Another gun, loaded.
        public void Give(GunDesign d)
        {
            gun.Build(d);
            n = d.Numbers();
            left = n.shots;
            reload = 0f;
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

        public Vector3 Feet => at;
        public float Wide => wide;
        public bool Able => Standing && !limping && mood != Mood.Flee;
        public float Haste => Mathf.Clamp01(speed / FightPace);
        public float Low => ducked;
        /// How far off the one it fights is.
        float Off => foe == null ? 99f : Flat(foe.Feet - at).magnitude;

        /// Another soldier hit it.
        public void Hurt(float damage, Vector3 from) => Struck(Side == Side.Yours ? damage * Spork.Menu.GameSettings.Hurts : damage, from, Middle);

        public bool Crossed(Vector3 a, Vector3 b, out Vector3 where)
        {
            where = b;
            if (!Standing) return false;
            float top = tall * Mathf.Lerp(1f, 0.65f, ducked);
            var on = new Vector3(at.x, Mathf.Clamp(b.y, at.y + 0.1f, at.y + Mathf.Max(0.2f, top - wide * 0.4f)), at.z);
            return (b - on).sqrMagnitude < wide * wide;
        }

        /// You hit it.
        public bool Hit(float damage, Vector3 from, Vector3 hitAt)
        {
            if (!Standing || limping) return false;
            camp.onShot?.Invoke(this);
            return Struck(damage, from, hitAt);
        }

        bool Struck(float damage, Vector3 from, Vector3 hitAt)
        {
            if (!Standing || limping) return false;
            if (Shielded(from))
            {
                game.noises.Play(Noise.Shield, hitAt);
                // Splinters; and a heavy shot knocks the shield down for a moment.
                game.look.puffs.Burst(hitAt + Flat(from - at).normalized * 0.3f, 0.06f, 8, 2f, 0.45f, 0.14f, new Color(0.7f, 0.52f, 0.38f, 0.8f), 5f);
                game.sparks.Chips(hitAt, Flat(from - at).normalized, 9, new Color(0.58f, 0.4f, 0.26f), 3f, true);
                if (damage >= KnockFrom) lowered = 1.8f;
                camp.camps.town?.ShieldHit(lowered > 0f);
                if (mood != Mood.Flee) Alarm(from);
                return false;
            }
            health -= damage;
            hurt = 0f;
            if (health > 0f) game.noises.Play(Noise.Enemyhit, Middle);
            // (No blood: a puff of dust out of its clothes.)
            game.look.puffs.Burst(hitAt, 0.08f, 6, 1.3f, 0.5f, 0.16f, new Color(0.95f, 0.88f, 0.75f, 0.6f), 2f);
            if (health <= 0f)
            {
                if (camp.Falls(this)) Fall();
                return true;
            }
            if (foe == null || !foe.Able) where = from;
            if (mood != Mood.Flee) Alarm(from);
            if (Afraid) Run();
            return true;
        }

        /// Badly hurt, or hurt and nearly alone.
        bool Afraid => !leader && !perch && !camp.spears && camp.fights != Fighter.Big && Side != Side.Yours && (health < most * 0.18f || health < most * 0.4f && camp.Up <= 1);

        void Fall()
        {
            Set(Mood.Down);
            game.noises.Play(Noise.Faint, Middle);
            foreach (var e in body.eyes) e.shut = 1f;
            game.look.puffs.Burst(at + Vector3.up * 0.2f, 0.5f, 10, 1.2f, 0.7f, 0.3f, LandLook.Dust(at, 0.6f), 2f);
        }

        public void Run()
        {
            // (From a raft there is nowhere to go.)
            if (!Standing || mood == Mood.Flee || deck.HasValue) return;
            Set(Mood.Flee);
            camp.camps.News("One of them runs away!");
            going = false;
            // Away from you, to where one can get on foot.
            var fear = foe != null ? foe.Feet : game.player.transform.position;
            var off = Flat(at - fear).normalized;
            float best = float.MinValue;
            for (int i = 0; i < 16; i++)
            {
                var p = game.Ground(at + Quaternion.Euler(0f, i * 22.5f, 0f) * off * (i % 2 == 0 ? 45f : 30f));
                if (!game.finder.Stands(p)) continue;
                float good = Flat(p - fear).magnitude;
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
            if (Side == Side.Yours) { shout = 0.2f; return; }
            if (told) { shout += 0.5f; return; }
            // (Whoever saw you first shoots from where it stands; the others look for a good place.)
            spotIn = 2.4f;
            wait = 0.5f;
            game.noises.Play(Noise.Alarm, Middle);
            foreach (var s in camp.soldiers) if (s != this && Flat(s.at - at).magnitude < 26f) s.Alarm(from, true);
        }

        /// Something over there: it goes to look.
        public void Wonder(Vector3 from)
        {
            if (mood > Mood.Look || Side == Side.Yours) return;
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

        /// Those with spears mind only who comes close; how fast they run, how far a spear gets, and what it does.
        public const float SpearSees = 18f, SpearPace = 4.4f, SpearGets = 2.1f, SpearHurts = 11f, JabFor = 0.85f;

        public bool CanSee() => CanSee(game.player);

        /// (A soldier that ducks is harder to see too.)
        /// (Raiders that attack the town come close first.)
        float Sight(IFoe f) => camp.raid ? 26f : camp.spears && mood < Mood.Fight ? Mathf.Min(SpearSees, ReferenceEquals(f, game.player) ? SightRange : SpearSees) : ReferenceEquals(f, game.player) ? SightRange : mood == Mood.Fight || Side == Side.Yours ? SeeFight : SeeFar * Mathf.Lerp(1f, 0.45f, f.Low) * Mathf.Lerp(1f, 0.6f, game.day.Night);

        public bool CanSee(IFoe p)
        {
            float away = Flat(p.Feet - at).magnitude;
            if (away > Sight(p)) return false;
            float half = mood == Mood.Fight ? 180f : camp.spears ? 110f : mood == Mood.Look ? 75f : 60f;
            if (away > 2.2f && Side != Side.Yours && Vector3.Angle(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, Flat(p.Feet - at)) > half) return false;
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
            if (mood == Mood.Gone || indoors) return;
            clock += dt;
            since += dt;
            hurt += dt;
            firing -= dt;
            lowered -= dt;
            if (mood != Mood.Fight) charge = 0f;
            speed = 0f;
            float away = Away;
            // (Your own get well again, like you.)
            if (Side == Side.Yours && hurt > FirstPerson.HealsAfter && !limping) health = Mathf.Min(most, health + 10f * dt);
            if (mood != Mood.Down)
            {
                Watch(dt);
                if (stumble > 0f) Stumble(dt);
                else if (Side == Side.Yours && mood != Mood.Fight) Follow(dt);
                else switch (mood)
                {
                    case Mood.Calm: Idle(dt); break;
                    case Mood.Look: Search(dt); break;
                    case Mood.Fight: Fight(dt, Off); break;
                    case Mood.Flee: Flee(dt, away); break;
                }
            }
            else if (since > DownFor) { Leave(); return; }
            Show(dt);
        }

        void Watch(float dt)
        {
            unseen += dt;
            look -= dt;
            if (look <= 0f)
            {
                look = 0.16f;
                // The nearest one it can see; it stays with the one it has if that isn't much further off.
                sees = false;
                float best = float.MaxValue;
                IFoe found = null;
                if (!limping)
                    foreach (var f in camp.camps.FoesOf(this))
                    {
                        float d = Flat(f.Feet - at).magnitude * (ReferenceEquals(f, foe) ? 0.75f : 1f);
                        if (d >= best || !CanSee(f)) continue;
                        (best, found) = (d, f);
                    }
                if (found != null) { foe = found; sees = true; }
                else if (foe != null && !foe.Able) foe = null;
            }
            if (foe == null) sees = false;
            if (sees) { where = foe.Feet; unseen = 0f; }
            if (Side == Side.Yours)
            {
                if (sees && mood != Mood.Fight) Alarm(where);
                return;
            }
            if (mood > Mood.Look) return;
            float away = Off;
            if (sees) notice += dt * Mathf.Lerp(1.6f, 0.3f, away / Sight(foe)) * (foe.Haste > 1.2f ? 1.5f : 1f);
            else notice = Mathf.Max(0f, notice - dt * 0.25f);
            if (notice >= 1f) Alarm(where);
            else if (notice > 0.35f && mood == Mood.Calm) Wonder(where);
        }

        void Idle(float dt)
        {
            ducked = Mathf.MoveTowards(ducked, 0f, dt * 4f);
            // (The chief of the town stays by its fire, and turns to you.)
            if (leader && Side == Side.Town && !camp.camps.town.Foes)
            {
                if (Flat(home - at).magnitude > 0.8f) { Head(home); Go(dt, CalmPace); }
                else if (Away < 12f) Face(game.player.transform.position, 90f, dt);
                return;
            }
            spotIn -= dt;
            if (spotIn <= 0f)
            {
                // A little walk, or a look round.
                spotIn = Random.Range(4f, 11f);
                var p = game.Ground(home + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * (camp.spears ? 11f : 4f));
                if (!perch && Random.value < 0.6f && Flat(p - camp.at).magnitude > 2f && game.finder.Stands(p)) Head(p); else if (!going) turnTo = Random.value * 360f;
            }
            if (going) Go(dt, CalmPace); else yaw = Mathf.MoveTowardsAngle(yaw, turnTo, 60f * dt);
        }

        float turnTo;
        /// How it gets on, for the checks.
        public string Doing => $"{(going ? "goes" : "stands")}, {way.Count} corners, next {(way.Count > 0 ? Flat(way[0] - at).magnitude : 0f):0.0} m, goal {Flat(goal - at).magnitude:0} m, stuck {stuck:0.0}, ducked {ducked:0.0}, shout {shout:0.0}, at {at}";

        void Search(float dt)
        {
            ducked = Mathf.MoveTowards(ducked, 0f, dt * 4f);
            // First it turns to it, then it goes there, looks about and goes home.
            if (since < 1.2f) { going = false; Face(where, 200f, dt); return; }
            if (since > 16f) { Rest(); return; }
            if (perch) { Face(where, 120f, dt); return; }
            if (Flat(where - at).magnitude > 3f && Flat(where - camp.at).magnitude < camp.leash) { Head(where); Go(dt, LookPace); }
            else { going = false; yaw += Mathf.Sin(since * 1.3f) * 70f * dt; }
        }

        /// Never mind.
        public void Rest()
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
            if (Side == Side.Yours)
            {
                // Back to you when there is nobody left, or when you are far off.
                if (unseen > (foe == null ? 1f : 4f) || camp.camps.CalledOff(this)) { Set(Mood.Calm); notice = 0f; going = false; return; }
            }
            else if (Flat(at - camp.at).magnitude > (camp.helping ? 400f : camp.leash + 8f) || unseen > (camp.raid ? 60f : camp.helping ? 45f : camp.spears ? 7f : 14f))
            {
                if (camp.Quiet && Side == Side.Raiders) camp.camps.News("They have lost you.");
                Rest();
                return;
            }
            if (camp.spears) { Charge(dt, away); return; }
            if (Kind == Fighter.Big) { Heavy(dt, away); return; }
            spotIn -= dt;
            if (spotIn <= 0f) { spotIn = Random.Range(3.5f, 6f); Spot(); }
            bool far_ = going && Flat(goal - at).magnitude > 0.6f;
            if (far_) Go(dt, FightPace * (shield != null ? 0.6f : 1f)); else { going = false; Face(where, shield != null ? 75f : 220f, dt); }
            // Behind a wall it ducks while it waits.
            bool hides = !far_ && covered && (reload > 0f || wait > 0.5f);
            ducked = Mathf.MoveTowards(ducked, hides ? 1f : 0f, dt * 4f);
            if (reload > 0f) { reload -= dt; if (reload <= 0f) left = n.shots; return; }
            wait -= dt;
            if (!sees || Walks && !OnTheMove || ducked > 0.4f || wait > 0f || away > n.reach * 1.6f || !camp.camps.MayShoot(this)) return;
            Shoot();
        }

        /// It shoots while it walks, too (not from behind a shield, and nobody can do that with a long gun).
        bool OnTheMove => Kind != Fighter.Shield && gun.design.type != GunType.Sniper;
        bool Walks => going && speed > 2f;

        /// With a big gun: straight at you, then it stands still, loads (you see it glow), and shoots.
        void Heavy(float dt, float away)
        {
            ducked = Mathf.MoveTowards(ducked, 0f, dt * 4f);
            if (reload > 0f) { reload -= dt; if (reload <= 0f) left = n.shots; }
            wait -= dt;
            float like = gun.design.type == GunType.Shotgun ? 13f : 26f;
            if (charge > 0f)
            {
                Face(where, 130f, dt);
                firing = 0.5f;
                charge += dt;
                if (charge < ChargeFor) return;
                charge = 0f;
                if (sees) Shoot();
                return;
            }
            if (sees && wait <= 0f && reload <= 0f && away < like * 1.5f && camp.camps.MayShoot(this)) { going = false; charge = Mathf.Max(dt, 1e-4f); firing = 0.5f; return; }
            spotIn -= dt;
            if (spotIn <= 0f) { spotIn = 0.5f; if (!sees || away > like) Head(where); else going = false; }
            if (going) Go(dt, FightPace * 1.15f); else Face(where, 220f, dt);
        }

        /// Throwing: drawing back (seconds left), until it may throw again, and until it has its next spear in its hands.
        float toss, tossIn = 0.6f, empty;
        public const float TossFor = 0.75f, TossNear = 6f, TossFar = 17f, NextSpear = 2.6f;
        public int tosses;
        public bool Tossing => toss > 0f;
        public bool HasSpear => camp.spears && empty <= 0f;

        void Throw()
        {
            tosses++;
            fired++;
            empty = NextSpear;
            tossIn = Random.Range(5f, 8f);
            if (foe == null) return;
            // (Where you are going, but only a little: whoever steps aside gets away.)
            var to = foe.Middle + Random.insideUnitSphere * 0.35f;
            camp.camps.thrown.Add(new ThrownSpear(camp.camps, this, gun.transform.position + Vector3.up * 0.25f, to, gun.transform.lossyScale.x));
        }

        /// Pushed back by a fist: it stumbles, and what it was about to do comes to nothing.
        public void Shove(Vector3 from)
        {
            if (!Standing || perch) return;
            shoved = Flat(at - from).normalized * 7.5f;
            stumble = StumbleFor;
            jab = toss = charge = firing = 0f;
            if (shield != null) lowered = Mathf.Max(lowered, 1.8f);
            wait = Mathf.Max(wait, 0.7f);
        }

        Vector3 shoved;
        public float stumble;
        public const float StumbleFor = 0.55f;

        void Stumble(float dt)
        {
            stumble -= dt;
            shoved *= Mathf.Exp(-6f * dt);
            var p = game.Ground(at + shoved * dt);
            if (!game.finder.Stands(p) || camp.camps.town?.wall != null && camp.camps.town.wall.Blocks(at, p)) return;
            at = new Vector3(p.x, game.finder.GroundY(p.x, p.z), p.z);
        }

        float jab;

        /// With a spear: right up to you, draw back, and stab. (You see it coming, and can step back.)
        void Charge(float dt, float away)
        {
            ducked = Mathf.MoveTowards(ducked, 0f, dt * 4f);
            wait -= dt;
            empty -= dt;
            tossIn -= dt;
            if (toss > 0f)
            {
                // Drawn back, it stands still: now you can step aside.
                going = false;
                Face(where, 200f, dt);
                toss -= dt;
                if (toss <= 0f && sees) Throw();
                return;
            }
            float gets = SpearGets + wide + (foe != null ? foe.Wide : 0f);
            bool Reach(float more) => foe != null && foe.Able && away < gets + more && Mathf.Abs(foe.Feet.y - at.y) < 1.8f;
            if (jab > 0f)
            {
                float was = jab;
                jab -= dt;
                Face(where, 120f, dt);
                if (was <= JabFor * 0.4f || jab > JabFor * 0.4f) return;
                fired++;
                if (!Reach(0.3f) || Vector3.Angle(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, Flat(foe.Feet - at)) > 45f) return;
                struck++;
                foe.Hurt(SpearHurts, at);
                return;
            }
            if (sees && foe != null && foe.Able && empty <= 0f && tossIn <= 0f && away > TossNear && away < TossFar) { toss = TossFor; return; }
            // (Without a spear it keeps a little away.)
            if (empty > 0f && away < 5.5f) { going = false; Face(where, 300f, dt); return; }
            if (sees && Reach(-0.2f))
            {
                going = false;
                Face(where, 300f, dt);
                if (wait <= 0f) { jab = JabFor; wait = JabFor + Random.Range(0.5f, 0.9f); }
                return;
            }
            spotIn -= dt;
            if (spotIn <= 0f) { spotIn = 0.25f; Head(where); }
            // (You are always a little faster when you run.)
            if (going) Go(dt, Mathf.Min(SpearPace, game.player.TopSpeed * FirstPerson.RunBoost * 0.9f)); else Face(where, 220f, dt);
        }

        bool covered;

        /// Somewhere to shoot from: behind a low wall, or at the right distance for its gun.
        void Spot()
        {
            covered = false;
            if (perch) return;
            if (flank != 0 && unseen < 8f)
            {
                // Round you, out of the way your friends come from.
                var side = Quaternion.Euler(0f, flank * 115f, 0f) * Flat(camp.at - where).normalized;
                if (Flat(at - where).magnitude > 6f && Vector3.Angle(Flat(at - where), side) > 30f && game.finder.Snap(game.Ground(where + side * 15f), 6f, out var round)) { Head(round); if (going) return; }
            }
            float best = float.MaxValue, like = gun.design.type switch { GunType.Shotgun => 8f, GunType.Fast => 13f, GunType.Sniper => 28f, _ => 16f };
            var you = where + Vector3.up * 1f;
            if (unseen > 3f && Side != Side.Yours) { if (!camp.raid) Head(where); return; }
            void Try(Vector3 p, bool wall)
            {
                float off = Flat(p - at).magnitude, to = Flat(p - where).magnitude;
                float bad = off * 0.5f + Mathf.Abs(to - like) * 0.6f - (wall ? 7f : 0f) + Random.value * 3f;
                if (to < 4f || bad >= best || !game.finder.Stands(p) || camp.soldiers.Exists(s => s != this && s.Standing && Flat((s.going ? s.goal : s.at) - p).magnitude < 1.4f) || !Clear(game, p + Vector3.up * tall * 0.8f, you)) return;
                best = bad;
                goal = p;
                covered = wall;
            }
            foreach (var w in camp.camps.CoversNear(at)) Try(game.Ground(w + Flat(w - where).normalized * 1.15f), true);
            for (int i = 0; i < 6; i++)
            {
                var p = game.Ground(at + Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward * Random.Range(2f, 7f));
                if (Side == Side.Yours ? Flat(p - camp.camps.squad.Rally(this)).magnitude < 18f : Flat(p - camp.at).magnitude < camp.leash * 0.8f) Try(p, false);
            }
            if (best < float.MaxValue) Head(goal);
        }

        void Shoot()
        {
            var type = gun.design.type;
            var p = foe;
            if (p == null || !p.Able) return;
            Vector3 from = gun.muzzle.position, to = p.Middle;
            float far = Mathf.Max(1f, (to - from).magnitude);
            // The first one always misses; after that it gets a little better. Whoever runs is harder to hit.
            Vector3 way = (to - from) / far, side = Vector3.Cross(Vector3.up, way).normalized;
            if (shots == 0) way = ((to + side * (Random.value < 0.5f ? -1f : 1f) * Random.Range(1.1f, 1.7f) + Vector3.up * Random.Range(0f, 0.6f)) - from).normalized;
            else
            {
                float stray = Mathf.Max(4.6f, 6.6f - 0.3f * shots) + 3f * Mathf.Clamp01(p.Haste);
                if (Side == Side.Yours || camp.fights == Fighter.Clever) stray *= 0.8f;
                if (Kind == Fighter.Big) stray *= 0.75f;
                if (Side != Side.Yours) stray *= Tough.Stray(camp.from);
                if (Walks) stray *= 1.35f;
                var off = Random.insideUnitCircle * stray;
                way = Quaternion.AngleAxis(off.x, Vector3.up) * Quaternion.AngleAxis(off.y, side) * way;
            }
            shots++;
            fired++;
            firing = 0.9f;
            bool hit = Reaches(from, way, Mathf.Min(far + 25f, 70f), out var end) && shots > 1;
            Flash(from, end);
            // (Those of the tribe with the big guns, on its walls too.)
            game.noises.Play(camp.fights == Fighter.Big ? Noise.Biggun : WarSounds.Of(type), from);
            if (hit)
            {
                struck++;
                // (Your squad hits with half of what your guns can do; the others are easy on all of you.)
                p.Hurt(Kind == Fighter.Big ? BigHurts : (camp.fights == Fighter.Shield ? 0.5f : 1f) * (Side == Side.Yours ? n.DamageAt(far) * n.pellets * 0.5f : type switch { GunType.Shotgun => Mathf.Lerp(16f, 5f, (far - 7f) / 12f), GunType.Fast => 4f, GunType.Sniper => 22f, _ => 9f } * Tough.Hurt(camp.from)), at);
            }
            left--;
            burst++;
            bool on = type == GunType.Fast && burst < 4;
            if (!on) burst = 0;
            wait = on ? 0.14f : type switch { GunType.Shotgun => 2.2f, GunType.Fast => 1.8f, GunType.Sniper => 3.4f, _ => 1.3f } * Random.Range(0.85f, 1.25f);
            if (Kind == Fighter.Big) wait = Random.Range(2.4f, 3.4f);
            if (left <= 0) { reload = n.reload * 1.4f; burst = 0; }
        }

        /// Does a shot this way get to you, and where does it end?
        bool Reaches(Vector3 from, Vector3 way, float most, out Vector3 end)
        {
            var p = foe;
            for (float t = 0.3f; t < most; t += 0.2f)
            {
                end = from + way * t;
                if (WarStage.Shooting.Solid(game, end))
                {
                    if (Island.Depth(end.x, end.z) <= 0f) game.sparks.Chips(end, -way, 4, LandLook.Dust(end, 1f));
                    if (Island.Depth(end.x, end.z) <= 0f) game.look.puffs.Burst(end, 0.05f, 3, 1.2f, 0.5f, 0.16f, LandLook.Dust(end, 0.5f), 4f);
                    return false;
                }
                var feet = p.Feet;
                var on = new Vector3(feet.x, Mathf.Clamp(end.y, feet.y + 0.2f, p.Eye.y - 0.1f), feet.z);
                if ((end - on).sqrMagnitude < p.Wide * p.Wide) return true;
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
            game.sparks.Flash(from, way, 2.2f);
            game.sparks.Trail(from, to, 0.035f);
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

        /// All is lost: back to where it came from.
        public void RunHome()
        {
            Set(Mood.Flee);
            Head(home);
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
            notice = reload = wait = shout = firing = ducked = kick = jab = charge = lowered = toss = empty = stumble = 0f;
            tossIn = 0.6f;
            unseen = hurt = 99f;
            sees = going = covered = limping = indoors = false;
            foe = null;
            foreach (var e in body.eyes) e.shut = 0f;
            mark.gameObject.SetActive(true);
            gameObject.SetActive(true);
            Show(0f);
        }

        /// Somewhere else, at once (nobody is looking).
        public void PutAt(Vector3 p, float facing)
        {
            at = p;
            yaw = facing;
            going = false;
            way.Clear();
        }

        /// Beaten, but it doesn't fall over.
        public void Limp()
        {
            Rest();
            limping = true;
            health = 1f;
            since = 0f;
        }

        /// On into the town (the raiders).
        public void March(Vector3 to)
        {
            if (mood < Mood.Fight) { Alarm(to, true); return; }
            where = to;
            if (going) return;
            // (Something may stand just there.)
            var by = game.Ground(to + Flat(at - to).normalized * 4.5f);
            Head(game.finder.Snap(by, 5f, out var free) ? free : by);
        }

        public void Mark(bool on) => mark.gameObject.SetActive(on);
        /// Its sign goes with it.
        public void Forget() { if (mark != null) CellAssets.Kill(mark.gameObject); }

        /// Walking there at this pace, wherever it was.
        public void CarryAt(Vector3 p, float facing, float pace, float dt)
        {
            PutAt(p, facing);
            Set(Mood.Calm);
            clock += dt;
            hurt = 99f;
            ducked = 0f;
            speed = pace;
            Show(dt);
        }

        // ---------- Your squad ----------

        /// To its place beside you, or where you told it to stay. It walks, runs when it is far behind, and ducks when you do.
        void Follow(float dt)
        {
            var p = game.player;
            ducked = Mathf.MoveTowards(ducked, !limping && p.ducked > 0.5f && Away < 25f ? 1f : 0f, dt * 4f);
            var to = post ?? home;
            float off = Flat(to - at).magnitude;
            if (off > (going ? 0.7f : 1.8f))
            {
                Head(to);
                float pace = limping ? 1.6f : off > 7f ? Mathf.Max(5.2f, p.TopSpeed * FirstPerson.RunBoost * 1.05f) : Mathf.Lerp(1.6f, Mathf.Max(3.2f, p.TopSpeed), (off - 1f) / 4f);
                Go(dt, pace * Mathf.Lerp(1f, 0.6f, ducked));
            }
            else
            {
                going = false;
                yaw = Mathf.MoveTowardsAngle(yaw, Away < 25f ? p.yaw : yaw, 90f * dt);
            }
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
            // (Two who want to go round the same corner needn't both touch it.)
            while (way.Count > 0 && (Flat(way[0] - at).magnitude < 0.35f || stuck > 0.2f && way.Count > 1 && Flat(way[0] - at).magnitude < 2f && game.finder.Straight(at, way[1]))) way.RemoveAt(0);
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
            // (Whoever comes first in the group goes on when they are in each other's way.)
            bool before = true;
            foreach (var s in camp.soldiers)
            {
                if (s == this) { before = false; continue; }
                if (s.Standing && (before || stuck < 0.3f || !s.going)) From(s.at, wide + s.wide);
            }
            From(game.player.transform.position, wide + FirstPerson.Radius + 0.1f);
            var p = game.Ground(at + step);
            if (!game.finder.Stands(p)) p = game.Ground(at + to.normalized * Mathf.Min(pace * dt, to.magnitude));
            // (A closed gate.)
            if (camp.camps.town?.wall != null && camp.camps.town.wall.Blocks(at, p)) p = at;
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
            // Hit by a fist it is lifted off its feet for a moment, and thrown back.
            float reel = stumble > 0f ? 1f - stumble / StumbleFor : 1f, thrown = Mathf.Sin(Mathf.PI * Mathf.Pow(reel, 0.6f));
            hop += 0.26f * Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Min(1f, reel * 1.7f)));
            var over = thrown > 0.001f ? Quaternion.AngleAxis(24f * thrown, Vector3.Cross(Vector3.up, shoved).normalized) : Quaternion.identity;
            transform.SetPositionAndRotation(at + Vector3.up * (hop + tip * wide * 0.55f), over * Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, (84f - bounce) * tip));
            body.airborne = hop > 0.02f || tip > 0.1f;
            bool knows = mood == Mood.Look || mood == Mood.Fight;
            body.lookAt = knows && tip <= 0f ? where + Vector3.up : (Vector3?)null;
            body.lean = new Vector3(hurt < 0.35f ? -14f * Mathf.Sin(hurt / 0.35f * Mathf.PI) : limping ? 9f : 0f, 0f, limping ? 6f * Mathf.Sin(clock * 7f) : 0f);
            foreach (var e in body.eyes) e.wide = mood == Mood.Flee || hurt < 0.5f ? 22f : 0f;
            far.Show(away < 34f || mood == Mood.Down);
            body.Tick(dt, mood == Mood.Down ? 0f : speed / full);
            if (far.Near) body.Animate(clock); else far.Pose();

            // The gun points at you when it fights, else a little down.
            kick *= Mathf.Exp(-9f * dt);
            var fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            bool hide = gunAway || camp.spears && empty > 0f;
            if (gun.gameObject.activeSelf == hide) gun.gameObject.SetActive(!hide);
            var aim = mood == Mood.Fight && shout < 0.5f && foe != null ? (foe.Middle - gun.transform.position).normalized : mood == Mood.Down ? transform.forward : (fwd + Vector3.down * 0.3f).normalized;
            // (A spear stands up while it isn't needed.)
            if (camp.spears && mood < Mood.Fight) aim = (fwd * 0.35f + Vector3.up).normalized;
            else if (Vector3.Angle(fwd, Flat(aim)) > 75f) aim = fwd;
            gun.transform.rotation = Quaternion.Slerp(gun.transform.rotation, Quaternion.LookRotation(aim, mood == Mood.Down ? transform.up : Vector3.up) * Quaternion.Euler(-9f * kick, 0f, 0f), dt > 0f ? 1f - Mathf.Exp(-14f * dt) : 1f);

            if (camp.spears)
            {
                float k = 1f - jab / JabFor;
                float push = jab <= 0f ? 0f : k < 0.5f ? -0.4f * Mathf.SmoothStep(0f, 1f, k / 0.5f) : k < 0.62f ? Mathf.Lerp(-0.4f, 0.75f, (k - 0.5f) / 0.12f) : 0.75f * (1f - Mathf.SmoothStep(0f, 1f, (k - 0.62f) / 0.38f));
                gun.transform.localPosition = Vector3.zero;
                gun.transform.position += gun.transform.forward * push;
                // Up over its shoulder, and back.
                if (toss > 0f) { float b = Mathf.SmoothStep(0f, 1f, (TossFor - toss) / 0.35f); gun.transform.position += Vector3.up * 0.32f * b - gun.transform.forward * 0.55f * b; }
            }

            if (shield != null)
            {
                // Before it, down at its feet while it reloads, on its back when there is nothing to do.
                dropped = Mathf.MoveTowards(dropped, mood == Mood.Fight && (lowered > 0f || reload > 0f) || !Standing || limping ? 1f : 0f, dt * 5f);
                bool away_ = gunAway && mood < Mood.Fight;
                shield.localPosition = new Vector3(0f, Mathf.Lerp(0.86f, 0.5f, dropped), away_ ? -wide - 0.4f : Mathf.Clamp(nose, wide, 2.2f) + 0.3f) / full;
                shield.localRotation = Quaternion.Euler(Mathf.Lerp(0f, 34f, dropped), away_ ? 180f : 0f, 0f);
            }
            if (Kind == Fighter.Big)
            {
                if (glow == null) { Village.Piece(gun.transform, "glow", MeshKit.Cached("soldier glow", b => MeshKit.Sphere(b, MeshKit.TRS(Vector3.zero, Vector3.zero, Vector3.one), 14, 10)), CellAssets.glow, new Color(2.6f, 1.1f, 0.3f)); glow = gun.transform.GetChild(gun.transform.childCount - 1); }
                bool lit = charge > 0f;
                if (glow.gameObject.activeSelf != lit) glow.gameObject.SetActive(lit);
                if (lit) { glow.position = gun.muzzle.position; glow.localScale = Vector3.one * (0.015f + 0.06f * charge / ChargeFor * (1f + 0.15f * Mathf.Sin(clock * 40f))); }
            }

            bool q = mood == Mood.Look, c = mood == Mood.Fight && since < 2.2f && Side != Side.Yours;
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

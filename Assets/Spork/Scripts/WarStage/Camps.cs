using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// Finds free places round the middle of a camp or town.
    public class Plot
    {
        readonly WarStageGame g;
        readonly Vector3 at;
        /// The direction to your home, from which the places are counted.
        public readonly float home;
        public readonly List<(Vector3 at, float room)> used = new List<(Vector3, float)>();

        public Plot(WarStageGame game, Vector3 middle, float room)
        {
            g = game;
            at = middle;
            home = Quaternion.LookRotation(Vector3.ProjectOnPlane(g.startAt - at, Vector3.up)).eulerAngles.y;
            used.Add((at, room));
        }

        /// A free place this far from the middle, first in this direction.
        public Vector3? Room(float turn, float far, float room, float level = 1.8f)
        {
            for (int k = 0; k < 48; k++)
            {
                var p = g.Ground(at + Quaternion.Euler(0f, home + turn + (k % 24 + 1) / 2 * (k % 2 == 0 ? 15f : -15f), 0f) * Vector3.forward * (far + k / 24 * 1.6f));
                if (!g.Free(p, room) || g.finder.InWall(p.x, p.z) || Mathf.Abs(p.y - at.y) >= level || used.Exists(u => Vector3.ProjectOnPlane(u.at - p, Vector3.up).magnitude <= u.room + room)) continue;
                used.Add((p, room));
                return p;
            }
            return null;
        }
    }

    /// One camp of the gun lovers: two huts, a fire, low walls, a flag, a workbench, and those who live there. (The town's guards, the raiders that attack it and your squad
    /// are such a group too.)
    public class Camp
    {
        public Side side = Side.Raiders;
        public CreatureDesign looks;
        public int style;
        public Color colour;
        /// How far from here they go after somebody. Is it an attack on the town?
        public float leash = 42f;
        public bool raid;
        /// They have no guns but spears, and roam about: no camp, only a place.
        public bool spears;
        /// How they fight; and whether they run to help their town now.
        public Fighter fights;
        public bool helping;
        /// You shot one of them.
        public System.Action<Soldier> onShot;
        /// What happens when one is beaten: false if it doesn't fall over.
        public System.Func<Soldier, bool> onFall;
        public bool Falls(Soldier s) => onFall == null || onFall(s);
        public Camps camps;
        public int index;
        public Vector3 at, flagAt, benchAt;
        public Transform root, cloth, flames, bench;
        public readonly List<Vector3> covers = new List<Vector3>();
        public readonly List<Soldier> soldiers = new List<Soldier>();
        public bool taken;
        /// The parts you find here.
        public string[] gifts;
        /// Its basket, the shells in it, and how many there are (0: it is empty).
        public Transform basket, heap;
        public Vector3 basketAt;
        public int shells;
        /// How far your flag is up (0 to 1), and since it was raised.
        public float raised;
        /// How fast it goes up and down (all the way in a second is 1).
        public float pace = 1f / 1.6f;
        bool told;
        Color shown;

        public int Up => soldiers.Count(s => s.Able) + (reserve?.left ?? 0);
        /// Those you know of.
        public int Seen => soldiers.Count(s => s.Able) + (reserve != null && reserve.called ? reserve.left : 0);
        /// Who comes out of the huts when half of them are beaten (null: nobody), and from which island they are (that says how tough they are).
        public Reserve reserve;
        public int from;
        /// Nobody is left who fights.
        public bool Empty => Up == 0;
        public bool Fighting => soldiers.Exists(s => s.Fighting);
        /// Only one of them is still looking for you.
        public bool Quiet => soldiers.Count(s => s.Fighting) <= 1;

        public void Step(float dt, Vector3 you)
        {
            var g = camps.game;
            float away = Vector3.ProjectOnPlane(you - at, Vector3.up).magnitude;
            if (!taken && (away < (spears ? 75f : 130f) || Fighting))
            {
                foreach (var s in soldiers) s.Step(dt);
                reserve?.Step(dt);
            }
            if (side == Side.Raiders && !raid && !spears && !taken && Empty && !told) { told = true; camps.News("The camp is empty. Raise your flag!"); }
            Wave(dt);
            if (flames != null && away < 90f) Firelight.Flicker(flames, camps.clock + index, 0.62f);
            if (away < 40f) foreach (var s in soldiers) if (s.Standing) g.look.Tread(s.at, 0.6f);
        }

        /// The flag moves in the wind, and changes when it is yours.
        public void Wave(float dt)
        {
            raised = Mathf.MoveTowards(raised, taken ? 1f : 0f, dt * pace);
            if (taken) Repaint(dt);
            if (cloth != null) Flag(camps.clock);
        }

        /// It only blows in the wind.
        public void Blow() => Flag(camps.clock);

        /// Everything painted in their colour, how far it is from the flag, and how much of their colour is in it.
        List<(Renderer r, Color was, Color to, float far)> painted;
        /// How far round the flag it is your colour now.
        float spread = -1f;
        public float Front => spread;
        public const float SpreadPace = 9f;
        /// All of it is yours.
        public bool Repainted => painted != null && painted.Count == 0;

        /// Your colour runs over the whole camp, from the flag outwards: the huts' cloth and bands, the little flags, the bench.
        void Repaint(float dt)
        {
            if (Repainted) return;
            var mine = camps.game.Colour;
            if (painted == null)
            {
                painted = new List<(Renderer, Color, Color, float)>();
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (cloth != null && r.transform.IsChildOf(cloth) || r.GetComponentInParent<CreatureBody>(true) != null) continue;
                    if (!PowderHut.Painted(r, out var c)) continue;
                    bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f;
                    var to = Same(c, colour) ? mine : r.name == "young petals" ? c + (mine - colour) * 0.5f
                        // (The pale cloth and hides of the huts take some of it too.)
                        : Same(c, StrangerHuts.Hide) ? Color.Lerp(c, mine, 0.5f) : c;
                    if (!Same(to, c)) painted.Add((r, c, to, Vector3.ProjectOnPlane(r.bounds.center - flagAt, Vector3.up).magnitude));
                }
                // (It was yours already when you came.)
                if (raised >= 1f) spread = 999f;
            }
            if (raised < 0.55f) return;
            if (spread < 0f)
            {
                spread = 0f;
                var puffs = camps.game.look.puffs;
                for (int i = 0; i < 30; i++) { var way = Quaternion.Euler(0f, i * 12f, 0f) * Vector3.forward; puffs.Add(flagAt + Vector3.up * 0.5f + way * 0.6f, way * puffs.R(4f, 9f) + Vector3.up * puffs.R(0.5f, 2.2f), puffs.R(0.7f, 1.2f), 0.09f, 0.05f, mine, 2.5f, 1f); }
            }
            spread += dt * SpreadPace;
            for (int i = painted.Count - 1; i >= 0; i--)
            {
                var (r, was, to, far) = painted[i];
                float k = Mathf.Clamp01((spread - far) / 4f);
                if (k <= 0f) continue;
                if (r != null) PowderHut.Paint(r, Color.Lerp(was, to, k));
                if (k >= 1f || r == null) painted.RemoveAt(i);
            }
        }

        void Flag(float clock)
        {
            // The old one comes down, yours goes up.
            float k = raised < 0.5f ? 1f - raised * 2f : raised * 2f - 1f;
            var want = raised < 0.5f ? colour : camps.game.Colour;
            if (want != shown) { shown = want; foreach (var r in cloth.GetComponentsInChildren<Renderer>()) if (r.name == "cloth") PowderHut.Paint(r, want); }
            cloth.localPosition = new Vector3(0f, Mathf.Lerp(1.1f, Camps.PoleHigh - 0.95f, Mathf.SmoothStep(0f, 1f, k)), 0f);
            cloth.localRotation = Quaternion.Euler(0f, 38f + 7f * Mathf.Sin(clock * 1.7f + index), 3f * Mathf.Sin(clock * 2.3f));
        }

        public void Again()
        {
            if (taken) return;
            told = helping = false;
            reserve?.Again();
            foreach (var s in soldiers) s.Again();
        }
    }

    /// The three camps of the island: where they stand, who may shoot, and taking them.
    public class Camps
    {
        public const int Many = 3;
        public int MostAtOnce => Tough.AtOnce(game.data.war.at);
        public const float PoleHigh = 5.4f, Size = 9f;
        public static readonly string[][] Gifts = { new[] { "wide", "bell" }, new[] { "wrapped", "crown" }, new[] { "crystal", "drum" } };
        /// For each island its three camps: who carries what (the first one has the crown).
        static readonly GunType[][][] Guns =
        {
            new[]
            {
                new[] { GunType.Pistol, GunType.Pistol, GunType.Pistol },
                new[] { GunType.Shotgun, GunType.Pistol, GunType.Pistol, GunType.Fast },
                new[] { GunType.Fast, GunType.Pistol, GunType.Shotgun, GunType.Pistol, GunType.Sniper },
            },
            new[]
            {
                new[] { GunType.Shotgun, GunType.Pistol, GunType.Pistol, GunType.Pistol },
                new[] { GunType.Shotgun, GunType.Shotgun, GunType.Pistol, GunType.Pistol },
                new[] { GunType.Fast, GunType.Shotgun, GunType.Shotgun, GunType.Pistol, GunType.Pistol },
            },
            new[]
            {
                new[] { GunType.Shotgun, GunType.Shotgun, GunType.Pistol, GunType.Pistol },
                new[] { GunType.Sniper, GunType.Shotgun, GunType.Shotgun, GunType.Pistol, GunType.Pistol },
                new[] { GunType.Shotgun, GunType.Sniper, GunType.Shotgun, GunType.Sniper, GunType.Pistol },
            },
            new[]
            {
                new[] { GunType.Fast, GunType.Pistol, GunType.Pistol, GunType.Shotgun },
                new[] { GunType.Fast, GunType.Sniper, GunType.Shotgun, GunType.Pistol, GunType.Pistol },
                new[] { GunType.Fast, GunType.Fast, GunType.Sniper, GunType.Shotgun, GunType.Pistol, GunType.Pistol },
            },
        };

        public readonly WarStageGame game;
        public readonly List<Camp> all = new List<Camp>();
        public float clock;
        /// The spears in the air, and those that stick somewhere.
        public readonly List<ThrownSpear> thrown = new List<ThrownSpear>();
        /// Where the lanterns hang.
        public readonly List<Vector3> lamps = new List<Vector3>();
        public int Taken => all.Count(c => c.taken);
        /// Those with spears, alone or in pairs all over your island.
        public readonly List<Camp> roam = new List<Camp>();
        /// They leave you alone when there is peace with their town.
        public bool Hunting => town != null && town.kind == 0 && town.save.state == 0;
        public bool Fighting => all.Exists(c => !c.taken && c.Fighting) || roam.Exists(c => c.Fighting) || town != null && (town.raid != null || town.Fights) || landing != null && landing.Ashore;
        public Town town;
        public Squad squad;
        /// Those who come over the sea to your village (null: you aren't at home).
        public Landing landing;
        /// What lies on the beach, and what is in the baskets of the camps.
        public ShellHunt hunt;
        IEnumerable<Soldier> Landed => landing != null && landing.On ? landing.crew.soldiers : Enumerable.Empty<Soldier>();
        public IEnumerable<Soldier> Soldiers => all.Where(c => !c.taken).Concat(Hunting ? roam : Enumerable.Empty<Camp>()).SelectMany(c => c.soldiers);
        /// Everybody your shots can hit: not your own squad, nor people without guns.
        public IEnumerable<Soldier> Hittable => (town == null ? Soldiers : Soldiers.Concat(town.Armed)).Concat(Landed);

        /// Whom this one fights now.
        public IEnumerable<IFoe> FoesOf(Soldier s)
        {
            if (game.fallen > 0f || game.Sailing) yield break;
            switch (s.Side)
            {
                case Side.Raiders:
                    if (s.camp.spears && !Hunting) break;
                    if (game.player.Able) yield return game.player;
                    foreach (var m in squad.members) if (m.soldier.Able) yield return m.soldier;
                    if (town != null && s.camp == town.raid) foreach (var o in town.post.soldiers) if (o.Able && !o.leader) yield return o;
                    break;
                case Side.Town:
                    if (town.raid != null) foreach (var o in town.raid.soldiers) if (o.Able) yield return o;
                    if (!town.hostile) break;
                    if (game.player.Able) yield return game.player;
                    foreach (var m in squad.members) if (m.soldier.Able) yield return m.soldier;
                    break;
                default:
                    // They hold their fire until somebody fights, you shoot, or you say so.
                    foreach (var c in Hunting ? all.Concat(roam) : all) if (!c.taken && (c.Fighting || squad.loose > 0f && Flat(c.at - game.player.transform.position).magnitude < 75f || squad.Attacks(c))) foreach (var o in c.soldiers) if (o.Able) yield return o;
                    // (On their rafts they are too far off for your squad.)
                    if (landing != null && landing.Ashore) foreach (var o in Landed) if (o.Able) yield return o;
                    if (town == null) break;
                    if (town.raid != null) foreach (var o in town.raid.soldiers) if (o.Able) yield return o;
                    if (town.hostile && (town.Fights || squad.Attacks(town.post) || squad.loose > 0f && Flat(town.at - game.player.transform.position).magnitude < 75f)) foreach (var o in town.FriendsHere ? town.post.soldiers.Concat(town.friends.soldiers) : town.post.soldiers) if (o.Able) yield return o;
                    break;
            }
        }

        /// One of your squad stops fighting: you are far off.
        public bool CalledOff(Soldier s) => squad.order == Squad.Order.Follow && s.Away > 48f;

        public IEnumerable<Vector3> CoversNear(Vector3 p)
        {
            foreach (var c in all) if (Flat(c.at - p).magnitude < 45f) foreach (var w in c.covers) yield return w;
            if (town != null && Flat(town.at - p).magnitude < 50f) foreach (var w in town.post.covers) yield return w;
        }
        /// The camp whose flag you can raise now.
        public Camp AtFlag => all.Find(c => !c.taken && c.Empty && Flat(c.flagAt - game.player.transform.position).magnitude < 2.6f) ?? (town != null && town.GivesUp && Flat(town.post.flagAt - game.player.transform.position).magnitude < 2.6f ? town.post : null);

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        public void News(string words, bool bad = false) => game.hud?.events.Add(words, 5f, bad);

        public Camps(WarStageGame g)
        {
            game = g;
            var spots = Places(g, out var where);
            for (int i = 0; i < spots.Count; i++) all.Add(Make(i, spots[i]));
            if (where is Vector3 w) town = new Town(this, w);
            if (Hunting || town != null && town.kind == 0 && town.save.state == 1) Roam();
            squad = new Squad(this);
            if (!g.Overseas) landing = new Landing(this);
            hunt = new ShellHunt(this);
        }

        // ---------- Finding the places ----------

        /// Three level places with room, far from the village and from each other, where one can walk to: always the same on the
        /// same island.
        static List<Vector3> Places(WarStageGame g, out Vector3? town)
        {
            var can = new List<(Vector3 at, float bad, float far)>();
            var trees = g.island.obstacles;
            for (float x = -Island.CoastRadius; x <= Island.CoastRadius; x += 7f)
                for (float z = -Island.CoastRadius; z <= Island.CoastRadius; z += 7f)
                {
                    var p = g.Ground(new Vector3(x, 0f, z));
                    float far = Flat(p - g.fireAt).magnitude;
                    if (far < 62f || p.y < 0.9f || Island.Depth(x, z) > -0.5f || Flat(p - g.startAt).magnitude < 62f) continue;
                    float bad = 0f;
                    for (int k = 0; k < 12 && bad < 14f; k++)
                    {
                        var q = g.Ground(p + Quaternion.Euler(0f, k * 30f, 0f) * Vector3.forward * (k % 2 == 0 ? Size : 5f));
                        bad += Mathf.Abs(q.y - p.y) * 1.4f + (Island.Depth(q.x, q.z) > -0.2f ? 9f : 0f);
                    }
                    if (bad >= 14f) continue;
                    foreach (var o in trees)
                    {
                        float d = new Vector2(o.at.x - x, o.at.y - z).magnitude - o.radius;
                        if (d < 4.5f) bad += 12f; else if (d < Size) bad += 1.2f;
                    }
                    if (bad < 22f && g.finder.Stands(p)) can.Add((p, bad, far));
                }
            var way = new List<Vector3>();
            var found = new List<Vector3>();
            // The town first: on the far side, with your village across the island. It needs more room.
            town = null;
            float Wide(Vector3 p)
            {
                float bad = 0f;
                for (int k = 0; k < 16; k++)
                {
                    var q = g.Ground(p + Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward * (k % 2 == 0 ? 12f : 15f));
                    bad += Mathf.Abs(q.y - p.y) * 1.2f + (Island.Depth(q.x, q.z) > -0.2f ? 7f : 0f);
                }
                foreach (var o in trees) { float d = new Vector2(o.at.x - p.x, o.at.y - p.z).magnitude; if (d < 14f) bad += 1.5f; }
                return bad;
            }
            foreach (float across in new[] { 145f, 125f, 105f, 0f })
            {
                foreach (var c in can.Where(c => Vector3.Angle(Flat(c.at), Flat(g.startAt)) > across && (across == 0f || Flat(c.at).magnitude > 60f)).OrderBy(c => c.bad).Take(60).OrderBy(c => c.bad + Wide(c.at)).Take(8))
                    if (g.finder.Find(g.startAt, c.at, way) && g.finder.Find(c.at, g.startAt, way)) { town = c.at; break; }
                if (town != null) break;
            }
            var there = town;
            // The first one is the nearest; the bigger ones are further off. If need be closer together.
            foreach (float like in new[] { 85f, 135f, 190f })
                foreach (float apart in new[] { 85f, 65f, 45f, 30f })
                {
                    bool got = false;
                    foreach (var c in can.Where(c => found.All(f => Flat(f - c.at).magnitude > apart) && (there == null || Flat(there.Value - c.at).magnitude > Mathf.Max(55f, apart * 0.8f))).OrderBy(c => c.bad + Mathf.Abs(c.far - like) * 0.18f).Take(12))
                    {
                        if (!g.finder.Find(g.startAt, c.at, way) || !g.finder.Find(c.at, g.startAt, way)) continue;
                        found.Add(c.at);
                        got = true;
                        break;
                    }
                    if (got) break;
                }
            return found;
        }

        // ---------- Spears ----------

        public const int Spots = 9;

        /// Alone or in pairs, over the whole island: not near your village, your boat, a camp or the town. Always the same
        /// places on the same island.
        void Roam()
        {
            var dice = new System.Random(Island.Map * 13 + 5);
            var way = new List<Vector3>();
            for (int i = 0; i < 6000 && roam.Count < Spots; i++)
            {
                var p = game.Ground(new Vector3((float)dice.NextDouble() * 2f - 1f, 0f, (float)dice.NextDouble() * 2f - 1f) * Island.CoastRadius);
                bool Near(Vector3 q, float room) => Flat(p - q).magnitude < room;
                if (p.y < 0.9f || Island.Depth(p.x, p.z) > -0.5f || Near(game.startAt, 50f) || Near(game.fireAt, 50f) || Near(game.boat.beach, 38f) || Near(town.at, 42f)) continue;
                // (Out in the open, not down in a hole or on a ledge.)
                bool level = true;
                for (int k = 0; k < 16 && level; k++) level = Mathf.Abs(game.Ground(p + Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward * (k < 8 ? 5f : 11f)).y - p.y) < (k < 8 ? 1.3f : 3.2f);
                if (!level && i < 4500) continue;
                if (all.Exists(c => Near(c.at, 38f)) || roam.Exists(c => Near(c.at, i < 3000 ? 48f : 34f)) || !game.Free(p, 1.4f) || !game.finder.Stands(p) || !game.finder.Find(game.startAt, p, way)) continue;
                var post = town.post;
                var c = new Camp { camps = this, spears = true, index = 20 + roam.Count, at = p, looks = post.looks, style = post.style, colour = post.colour, leash = 38f, gifts = new string[0] };
                c.root = new GameObject("spears").transform;
                c.root.SetParent(game.transform, false);
                c.root.position = p;
                for (int k = 0; k < 1 + roam.Count % 3 % 2; k++) Settle(c, GunType.Pistol, game.Ground(p + new Vector3(k * 1.8f, 0f, 0f)), false);
                roam.Add(c);
            }
        }

        /// They are gone for good: the town is beaten. (Also for the checks of other things.)
        public void Disband()
        {
            foreach (var c in roam)
            {
                foreach (var s in c.soldiers) s.Forget();
                CellAssets.Kill(c.root.gameObject);
            }
            roam.Clear();
        }

        /// Peace: they lower their spears.
        public void LayDown() { foreach (var c in roam) foreach (var s in c.soldiers) if (s.Standing) s.Rest(); }

        // ---------- Building one ----------

        /// (Each piece is drawn as what it is by a word in its name: "drum hide" is hide, "logs wall" is logs.)
        public static void Part(Transform parent, string name, Color c, System.Action<MeshKit.Builder> build)
        {
            string of = name.EndsWith("painted band") ? "painted band" : name.EndsWith("cut ends") ? "cut ends" : name.Split(' ').FirstOrDefault(Craft.Knows) ?? name;
            Village.Piece(parent, of, MeshKit.Cached("camp " + name, build), CellAssets.part, c);
        }

        Camp Make(int i, Vector3 at)
        {
            var g = game;
            var raiders = g.data.war.RaidersOf(g.data.war.at).who;
            var c = new Camp { camps = this, looks = raiders.design, style = Mathf.Clamp(raiders.hut, 0, 3), colour = g.RaiderColour, index = i, at = at, gifts = g.Overseas ? new string[0] : Gifts[i], taken = g.data.war.CampsOf(g.data.war.at).Contains(i) };
            c.raised = c.taken ? 1f : 0f;
            c.root = new GameObject("camp " + i).transform;
            c.root.SetParent(g.transform, false);
            c.root.position = at;
            var dice = new System.Random(Island.Map * 7 + i);
            var plot = new Plot(g, at, 1.6f);
            c.from = g.data.war.at;
            var huts = new List<(Vector3, Vector3)>();
            Fire(c);
            foreach (float turn in new[] { 150f, 215f })
                if (plot.Room(turn, 6.4f, StrangerHuts.Radius) is Vector3 p)
                {
                    var hut = StrangerHuts.Hut(c.style, c.root, c.colour);
                    hut.SetPositionAndRotation(p, Quaternion.LookRotation(Flat(at - p)));
                    Block(p, StrangerHuts.Radius, 4f);
                    huts.Add(Door(p, at));
                }
            Flag(c, plot.Room(35f, 2.7f, 0.3f) ?? at + Vector3.right * 2.2f);
            Bench(c, plot.Room(-70f, 4.2f, 1f) ?? at + Vector3.left * 4f);
            for (int k = 0; k < 7; k++)
                if (plot.Room(k * 51f + dice.Next(-10, 10), k % 2 == 0 ? 8.6f : 15f, 1.25f, 3f) is Vector3 p) LowWall(c, p);
            Trimmings.Dress(this, c, plot, 9f, 3, true);
            g.finder.Changed(at, 20f);

            // Those who live here.
            if (!c.taken)
            {
                for (int k = 0; k < Guns[g.data.war.at][i].Length; k++) Settle(c, Guns[g.data.war.at][i][k], plot.Room(k * 137f, 3.4f + k % 3 * 1.3f, 0.6f) ?? at, k == 0);
                c.reserve = new Reserve(c, Tough.InHuts(c.from, i), huts);
                // (Over the sea one of them goes round behind you.)
                if (c.from > 0) c.soldiers[c.soldiers.Count - 1].flank = i % 2 * 2 - 1;
            }
            ShellHunt.Put(this, c, plot);
            Tidy(plot);
            c.Step(0f, at + Vector3.right * 200f);
            return c;
        }

        /// Inside a hut that looks this way, and before its door.
        public (Vector3 inside, Vector3 door) Door(Vector3 hut, Vector3 to)
        {
            var way = Flat(to - hut).normalized;
            return (game.Ground(hut + way * 1.1f), game.Ground(hut + way * (StrangerHuts.Radius + 0.7f)));
        }

        /// Somebody new in this group.
        public Soldier Settle(Camp c, GunType gun, Vector3 p, bool leader, bool perch = false)
        {
            if (!perch && !game.finder.Stands(p)) game.finder.Snap(p, 6f, out p);
            var s = new GameObject(c.side.ToString().ToLowerInvariant()).AddComponent<Soldier>();
            s.transform.SetParent(c.root, false);
            s.perch = perch;
            s.Init(game, c, gun, p, leader);
            c.soldiers.Add(s);
            return s;
        }

        public void Tidy(Plot plot) { foreach (var u in plot.used) keep.Add((u.at, u.room + 0.3f)); }

        public void Fire(Camp c)
        {
            c.flames = FirePit(c.root);
            Block(c.at, 0.75f, 0.5f);
        }

        /// Logs that lean together in a ring of stones, burning. (Gives back the flames.)
        public static Transform FirePit(Transform parent)
        {
            var firePit = new GameObject("fire").transform;
            firePit.SetParent(parent, false);
            Part(firePit, "stones", new Color(0.58f, 0.56f, 0.62f), b =>
            {
                for (int k = 0; k < 9; k++) MeshKit.Sphere(b, MeshKit.TRS(Round(k / 9f, 0.62f) + Vector3.up * 0.06f, new Vector3(0f, k * 47f, 0f), new Vector3(0.2f, 0.15f, 0.16f)), 9, 6, 0.12f, k + 1);
            });
            Part(firePit, "logs", StrangerHuts.Log, b => { for (int k = 0; k < 4; k++) StrangerHuts.Stick(b, Round(k / 4f, 0.5f) + Vector3.up * 0.05f, Round(k / 4f + 0.5f, 0.1f) + Vector3.up * 0.42f, 0.08f, 0.06f); });
            return Firelight.Flames(firePit);
        }

        public void Flag(Camp c, Vector3 p)
        {
            c.flagAt = p;
            var pole = new GameObject("flag").transform;
            pole.SetParent(c.root, false);
            pole.position = c.flagAt;
            Part(pole, "pole wood", StrangerHuts.Pole, b => { StrangerHuts.Stick(b, Vector3.down * 0.4f, Vector3.up * PoleHigh, 0.07f, 0.045f); MeshKit.Sphere(b, MeshKit.TRS(Vector3.up * PoleHigh, Vector3.zero, Vector3.one * 0.09f), 12, 8); });
            Block(c.flagAt, 0.12f, 4f);
            c.cloth = new GameObject("cloth holder").transform;
            c.cloth.SetParent(pole, false);
            Cloth(c.cloth, c.colour);
        }

        public static void Cloth(Transform t, Color colour) => Part(t, "cloth", colour, b => StrangerHuts.Sheet(b, 14, 8, (u, v) => new Vector3(0.05f + u * 1.55f, Mathf.Lerp(-0.5f, 0.5f, v) * (1f - 0.35f * u), 0.09f * Mathf.Sin(u * 7f) * u)));

        public void Bench(Camp c, Vector3 bench)
        {
            c.benchAt = bench;
            c.bench = GunBody.Bench(c.root, c.colour);
            c.bench.SetPositionAndRotation(bench, Quaternion.LookRotation(Vector3.Cross(Vector3.up, Flat(c.at - bench))));
            foreach (float s in new[] { -0.45f, 0.45f }) Block(c.bench.TransformPoint(0f, 0f, s), 0.45f, 0.85f);
        }

        /// A low wall: hidden behind it when you duck, over the top when you stand.
        public void LowWall(Camp c, Vector3 p)
        {
                    float high = Mathf.Clamp(game.player.tall * 0.72f, 0.85f, 1.35f);
                    var w = new GameObject("low wall").transform;
                    w.SetParent(c.root, false);
                    w.SetPositionAndRotation(p, Quaternion.LookRotation(Flat(p - c.at)));
                    w.localScale = new Vector3(1f, high, 1f);
                    Part(w, "logs wall", StrangerHuts.Log, b =>
                    {
                        for (int l = 0; l < 4; l++) StrangerHuts.Stick(b, new Vector3(-1.12f + 0.05f * (l % 2), 0.1f + l * 0.24f, 0f), new Vector3(1.12f - 0.06f * (l % 3), 0.1f + l * 0.24f, 0f), 0.125f, 0.115f);
                        foreach (float s in new[] { -0.8f, 0.8f }) foreach (float z in new[] { -0.17f, 0.17f }) StrangerHuts.Stick(b, new Vector3(s, -0.5f, z), new Vector3(s, 1.04f, z), 0.06f, 0.05f);
                    });
                    Part(w, "cord wall", StrangerHuts.Thatch, b => { foreach (float s in new[] { -0.8f, 0.8f }) StrangerHuts.Bent(b, 20, 0.025f, t => new Vector3(s, 0.86f, 0f) + new Vector3(0f, Mathf.Cos(t * StrangerHuts.Whole) * 0.06f, Mathf.Sin(t * StrangerHuts.Whole) * 0.24f)); });
                    foreach (float s in new[] { -0.78f, -0.26f, 0.26f, 0.78f }) Block(w.TransformPoint(s, 0f, 0f), 0.34f, high);
                    c.covers.Add(p);
        }

        /// Where no tall grass grows.
        readonly List<(Vector3 at, float room)> keep = new List<(Vector3, float)>();
        /// (dt 0: only that.)
        public void Tidy()
        {
            var you = game.cam.transform.position;
            foreach (var (p, room) in keep) if (room > 1.2f && Flat(p - you).magnitude < 45f) game.look.Keep(p, room);
        }

        static Vector3 Round(float k, float r) => new Vector3(Mathf.Cos(k * StrangerHuts.Whole) * r, 0f, Mathf.Sin(k * StrangerHuts.Whole) * r);
        public void Block(Vector3 p, float radius, float high)
        {
            p = game.Ground(p);
            game.island.obstacles.Add(new Island.Obstacle { at = new Vector2(p.x, p.z), radius = radius, top = p.y + high, foot = p.y });
        }

        /// The trodden ground of the camps (while the village's is worn).
        public void Wear(LandLook look)
        {
            foreach (var c in all) { look.Wear(c.at, 6.5f); look.Wear(c.benchAt, 1.8f); }
            town?.Wear(look);
        }

        // ---------- Every moment ----------

        public void Step(float dt)
        {
            clock += dt;
            foreach (var c in all) c.Step(dt, game.player.transform.position);
            foreach (var c in roam) c.Step(dt, game.player.transform.position);
            foreach (var t in thrown) t.Step(dt);
            thrown.RemoveAll(t => t.Gone);
            town?.Step(dt);
            landing?.Step(dt);
            squad.Step(dt);
            hunt.Step(dt);
        }

        /// Never more than so many shoot at you at once (`Tough.AtOnce`).
        /// (And only one with a big gun at a time.)
        public bool MayShoot(Soldier s) => s.camp.fights == Fighter.Big && !s.Shooting && Hittable.Any(o => o.Shooting && o.camp.fights == Fighter.Big) ? false : s.Side == Side.Yours || s.Shooting || (ReferenceEquals(s.foe, game.player) ? Hittable.Count(o => o.Shooting && ReferenceEquals(o.foe, game.player)) < MostAtOnce : Hittable.Count(o => o.Shooting) < MostAtOnce * 2);

        /// Your shot: heard as far as your gun is loud; and whoever it flies past notices in any case.
        public void Heard(Vector3 from, Vector3 to, float loud)
        {
            squad.loose = 5f;
            town?.Heard(from, loud);
            foreach (var s in town != null && town.Foes ? Hittable : Soldiers)
            {
                if (!s.Standing) continue;
                var on = from + Vector3.ClampMagnitude(Mathf.Max(0f, Vector3.Dot(s.Middle - from, (to - from).normalized)) * (to - from).normalized, (to - from).magnitude);
                if ((on - s.Middle).magnitude < 2.5f || Flat(from - s.at).magnitude < HearFar * loud * (s.camp.fights == Fighter.Big ? 1.6f : 1f)) s.Wonder(from);
            }
        }

        public const float HearFar = 42f;

        /// Your flag goes up; the parts and the workbench are yours.
        public void Take(Camp c)
        {
            if (c.taken) return;
            if (c.side == Side.Town) { town.Beaten(); return; }
            c.taken = true;
            var war = game.data.war;
            war.CampsOf(war.at).Add(c.index);
            News("The camp is yours!");
            Give(c.gifts);
            squad.New();
            town?.Thin();
            if (Taken == all.Count) News("All the camps on this island are yours!");
            if (Taken == Landing.CalledAfter && Landing.Calls(war, war.at)) News($"Word from home: boats of the {war.isles[war.at - 1].tribe.name} are on their way to your village!", true);
            game.Save();
        }

        /// New gun parts.
        public void Give(string[] parts)
        {
            var names = new List<string>();
            foreach (var id in parts)
                if (!game.data.war.gunParts.Contains(id)) { game.data.war.gunParts.Add(id); names.Add(GunParts.Get(id).name); }
            if (names.Count > 0) News($"New gun parts: {string.Join(" and ", names).ToLowerInvariant()}. Try them at the workbench here.");
        }

        /// You were beaten: the camps you haven't taken are as they were.
        public void Again() { foreach (var t in thrown) t.End(); thrown.Clear(); foreach (var c in all) c.Again(); foreach (var c in roam) c.Again(); town?.Again(); landing?.Again(); }
    }
}

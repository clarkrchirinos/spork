using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// One camp of the gun lovers: two huts, a fire, low walls, a flag, a workbench, and those who live there.
    public class Camp
    {
        public Camps camps;
        public int index;
        public Vector3 at, flagAt, benchAt;
        public Transform root, cloth, flames, bench;
        public readonly List<Vector3> covers = new List<Vector3>();
        public readonly List<Soldier> soldiers = new List<Soldier>();
        public bool taken;
        /// The parts you find here.
        public string[] gifts;
        /// How far your flag is up (0 to 1), and since it was raised.
        public float raised;
        bool told;
        Color shown;

        public int Up => soldiers.Count(s => s.Standing && s.mood != Soldier.Mood.Flee);
        /// Nobody is left who fights.
        public bool Empty => Up == 0;
        public bool Fighting => soldiers.Exists(s => s.Fighting);
        /// Only one of them is still looking for you.
        public bool Quiet => soldiers.Count(s => s.Fighting) <= 1;

        public void Step(float dt, Vector3 you)
        {
            var g = camps.game;
            float away = Vector3.ProjectOnPlane(you - at, Vector3.up).magnitude;
            if (!taken && away < 130f)
                foreach (var s in soldiers) s.Step(dt);
            if (!taken && Empty && !told) { told = true; camps.News("The camp is empty. Raise your flag!"); }
            raised = Mathf.MoveTowards(raised, taken ? 1f : 0f, dt / 1.6f);
            Flag(camps.clock);
            if (away < 90f) Firelight.Flicker(flames, camps.clock + index, 0.62f);
            if (away < 40f) foreach (var s in soldiers) if (s.Standing) g.look.Tread(s.at, 0.6f);
        }

        void Flag(float clock)
        {
            // The old one comes down, yours goes up.
            float k = raised < 0.5f ? 1f - raised * 2f : raised * 2f - 1f;
            var want = raised < 0.5f ? camps.game.RaiderColour : camps.game.Colour;
            if (want != shown) { shown = want; foreach (var r in cloth.GetComponentsInChildren<Renderer>()) if (r.name == "cloth") PowderHut.Paint(r, want); }
            cloth.localPosition = new Vector3(0f, Mathf.Lerp(1.1f, Camps.PoleHigh - 0.95f, Mathf.SmoothStep(0f, 1f, k)), 0f);
            cloth.localRotation = Quaternion.Euler(0f, 38f + 7f * Mathf.Sin(clock * 1.7f + index), 3f * Mathf.Sin(clock * 2.3f));
        }

        public void Again()
        {
            if (taken) return;
            told = false;
            foreach (var s in soldiers) s.Again();
        }
    }

    /// The three camps of the island: where they stand, who may shoot, and taking them.
    public class Camps
    {
        public const int Many = 3, MostAtOnce = 3;
        public const float PoleHigh = 5.4f, Size = 9f;
        public static readonly string[][] Gifts = { new[] { "wide", "bell" }, new[] { "wrapped", "crown" }, new[] { "crystal", "drum" } };
        static readonly GunType[][] Guns =
        {
            new[] { GunType.Pistol, GunType.Pistol, GunType.Pistol },
            new[] { GunType.Shotgun, GunType.Pistol, GunType.Pistol, GunType.Fast },
            new[] { GunType.Fast, GunType.Pistol, GunType.Shotgun, GunType.Pistol, GunType.Sniper },
        };

        public readonly WarStageGame game;
        public readonly List<Camp> all = new List<Camp>();
        public float clock;
        public int Taken => all.Count(c => c.taken);
        public bool Fighting => all.Exists(c => c.Fighting);
        public IEnumerable<Soldier> Soldiers => all.Where(c => !c.taken).SelectMany(c => c.soldiers);
        /// The camp whose flag you can raise now.
        public Camp AtFlag => all.Find(c => !c.taken && c.Empty && Flat(c.flagAt - game.player.transform.position).magnitude < 2.6f);

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        public void News(string words) => game.hud?.events.Add(words);

        public Camps(WarStageGame g)
        {
            game = g;
            var spots = Places(g);
            for (int i = 0; i < spots.Count; i++) all.Add(Make(i, spots[i]));
        }

        // ---------- Finding the places ----------

        /// Three level places with room, far from the village and from each other, where one can walk to: always the same on the
        /// same island.
        static List<Vector3> Places(WarStageGame g)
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
            // The first one is the nearest; the bigger ones are further off. If need be closer together.
            foreach (float like in new[] { 85f, 135f, 190f })
                foreach (float apart in new[] { 85f, 65f, 45f, 30f })
                {
                    bool got = false;
                    foreach (var c in can.Where(c => found.All(f => Flat(f - c.at).magnitude > apart)).OrderBy(c => c.bad + Mathf.Abs(c.far - like) * 0.18f).Take(12))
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

        // ---------- Building one ----------

        static void Part(Transform parent, string name, Color c, System.Action<MeshKit.Builder> build) => Village.Piece(parent, name, MeshKit.Cached("camp " + name, build), CellAssets.part, c);

        Camp Make(int i, Vector3 at)
        {
            var g = game;
            var c = new Camp { camps = this, index = i, at = at, gifts = Gifts[i], taken = g.data.war.camps.Contains(i) };
            c.raised = c.taken ? 1f : 0f;
            c.root = new GameObject("camp " + i).transform;
            c.root.SetParent(g.transform, false);
            c.root.position = at;
            var dice = new System.Random(Island.Map * 7 + i);
            var used = new List<(Vector3 at, float room)> { (at, 1.6f) };
            float home = Quaternion.LookRotation(Flat(g.startAt - at)).eulerAngles.y;

            // A free place this far from the fire, first in this direction.
            Vector3? Room(float turn, float far, float room, bool any = false)
            {
                for (int k = 0; k < 48; k++)
                {
                    var p = g.Ground(at + Quaternion.Euler(0f, home + turn + (k % 24 + 1) / 2 * (k % 2 == 0 ? 15f : -15f), 0f) * Vector3.forward * (far + k / 24 * 1.6f));
                    if (g.Free(p, room) && !g.finder.InWall(p.x, p.z) && Mathf.Abs(p.y - at.y) < (any ? 3f : 1.8f) && used.All(u => Flat(u.at - p).magnitude > u.room + room)) { used.Add((p, room)); return p; }
                }
                return null;
            }

            int shape = Mathf.Clamp(g.data.war.raiders.hut, 0, 3);
            var firePit = new GameObject("fire").transform;
            firePit.SetParent(c.root, false);
            Part(firePit, "stones", new Color(0.58f, 0.56f, 0.62f), b =>
            {
                for (int k = 0; k < 9; k++) MeshKit.Sphere(b, MeshKit.TRS(Round(k / 9f, 0.62f) + Vector3.up * 0.06f, new Vector3(0f, k * 47f, 0f), new Vector3(0.2f, 0.15f, 0.16f)), 9, 6, 0.12f, k + 1);
            });
            Part(firePit, "logs", StrangerHuts.Log, b => { for (int k = 0; k < 4; k++) StrangerHuts.Stick(b, Round(k / 4f, 0.5f) + Vector3.up * 0.05f, Round(k / 4f + 0.5f, 0.1f) + Vector3.up * 0.42f, 0.08f, 0.06f); });
            c.flames = Firelight.Flames(firePit);
            Block(at, 0.75f, 0.5f);
            foreach (float turn in new[] { 150f, 215f })
                if (Room(turn, 6.4f, StrangerHuts.Radius) is Vector3 p)
                {
                    var hut = StrangerHuts.Hut(shape, c.root, g.RaiderColour);
                    hut.SetPositionAndRotation(p, Quaternion.LookRotation(Flat(at - p)));
                    Block(p, StrangerHuts.Radius, 4f);
                }

            c.flagAt = Room(35f, 2.7f, 0.3f) ?? at + Vector3.right * 2.2f;
            var pole = new GameObject("flag").transform;
            pole.SetParent(c.root, false);
            pole.position = c.flagAt;
            Part(pole, "pole wood", StrangerHuts.Pole, b => { StrangerHuts.Stick(b, Vector3.down * 0.4f, Vector3.up * PoleHigh, 0.07f, 0.045f); MeshKit.Sphere(b, MeshKit.TRS(Vector3.up * PoleHigh, Vector3.zero, Vector3.one * 0.09f), 12, 8); });
            Block(c.flagAt, 0.12f, 4f);
            c.cloth = new GameObject("cloth holder").transform;
            c.cloth.SetParent(pole, false);
            Part(c.cloth, "cloth", g.RaiderColour, b => StrangerHuts.Sheet(b, 14, 8, (u, v) => new Vector3(0.05f + u * 1.55f, Mathf.Lerp(-0.5f, 0.5f, v) * (1f - 0.35f * u), 0.09f * Mathf.Sin(u * 7f) * u)));

            var bench = Room(-70f, 4.2f, 1f) ?? at + Vector3.left * 4f;
            c.benchAt = bench;
            c.bench = GunBody.Bench(c.root, g.RaiderColour);
            c.bench.SetPositionAndRotation(bench, Quaternion.LookRotation(Vector3.Cross(Vector3.up, Flat(at - bench))));
            foreach (float s in new[] { -0.45f, 0.45f }) Block(c.bench.TransformPoint(0f, 0f, s), 0.45f, 0.85f);

            // Low walls all round: hidden when you duck, over the top when you stand. Some further out, for whoever comes.
            float high = Mathf.Clamp(g.player.tall * 0.72f, 0.85f, 1.35f);
            for (int k = 0; k < 7; k++)
                if (Room(k * 51f + dice.Next(-10, 10), k % 2 == 0 ? 8.6f : 15f, 1.25f, true) is Vector3 p)
                {
                    var w = new GameObject("low wall").transform;
                    w.SetParent(c.root, false);
                    w.SetPositionAndRotation(p, Quaternion.LookRotation(Flat(p - at)));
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
            g.finder.Changed(at, 20f);

            // Those who live here.
            if (!c.taken)
                for (int k = 0; k < Guns[i].Length; k++)
                {
                    var p = Room(k * 137f, 3.4f + k % 3 * 1.3f, 0.6f) ?? at;
                    if (!g.finder.Stands(p)) g.finder.Snap(p, 6f, out p);
                    var s = new GameObject("raider").AddComponent<Soldier>();
                    s.transform.SetParent(c.root, false);
                    s.Init(g, c, Guns[i][k], p, k == 0);
                    c.soldiers.Add(s);
                }
            foreach (var u in used) keep.Add((u.at, u.room + 0.3f));
            c.Step(0f, at + Vector3.right * 200f);
            return c;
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
        void Block(Vector3 p, float radius, float high)
        {
            p = game.Ground(p);
            game.island.obstacles.Add(new Island.Obstacle { at = new Vector2(p.x, p.z), radius = radius, top = p.y + high, foot = p.y });
        }

        /// The trodden ground of the camps (while the village's is worn).
        public void Wear(LandLook look)
        {
            foreach (var c in all) { look.Wear(c.at, 6.5f); look.Wear(c.benchAt, 1.8f); }
        }

        // ---------- Every moment ----------

        public void Step(float dt)
        {
            clock += dt;
            foreach (var c in all) c.Step(dt, game.player.transform.position);
        }

        /// Never more than three shoot at once.
        public bool MayShoot(Soldier s) => s.Shooting || Soldiers.Count(o => o.Shooting) < MostAtOnce;

        /// Your shot: heard as far as your gun is loud; and whoever it flies past notices in any case.
        public void Heard(Vector3 from, Vector3 to, float loud)
        {
            foreach (var s in Soldiers)
            {
                if (!s.Standing) continue;
                var on = from + Vector3.ClampMagnitude(Mathf.Max(0f, Vector3.Dot(s.Middle - from, (to - from).normalized)) * (to - from).normalized, (to - from).magnitude);
                if ((on - s.Middle).magnitude < 2.5f || Flat(from - s.at).magnitude < HearFar * loud) s.Wonder(from);
            }
        }

        public const float HearFar = 42f;

        /// Your flag goes up; the parts and the workbench are yours.
        public void Take(Camp c)
        {
            if (c.taken) return;
            c.taken = true;
            var war = game.data.war;
            war.camps.Add(c.index);
            News("The camp is yours!");
            var names = new List<string>();
            foreach (var id in c.gifts)
                if (!war.gunParts.Contains(id)) { war.gunParts.Add(id); names.Add(GunParts.Get(id).name); }
            if (names.Count > 0) News($"New gun parts: {string.Join(" and ", names).ToLowerInvariant()}. Try them at the workbench here.");
            if (Taken == all.Count) News("All the camps on your island are yours!");
            game.Save();
        }

        /// You were beaten: the camps you haven't taken are as they were.
        public void Again() { foreach (var c in all) c.Again(); }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.TribeStage;
using UnityEngine;

namespace Spork.WarStage
{
    /// The main town of an island. At home the weak one, that hates guns: come without yours and talk, do three things for it
    /// or bring it shells (see TownTrust), and there is peace; or beat its few guards and its chief. Over the sea the one with the thick walls (peace is possible there
    /// too), the one with the big guns, and the one that is good at everything: those two only fight.
    /// (The camps at home are of the same tribe: those who took up guns, and do not listen to the chief any more.)
    public partial class Town
    {
        /// What is saved of it.
        [Serializable]
        public class Save
        {
            public TribeEntry tribe = new TribeEntry { name = "" };
            public int colour = -1;
            /// 0: nothing settled yet. 1: peace. 2: beaten.
            public int state;
            /// 0: you haven't talked. 1: take the camp. 2: bring the drum. 3: stand by them. 4: all done.
            public int step;
            /// You have their drum.
            public bool drum;
            /// How often you shot at them; and whether they still wait for you to make up for it.
            public int wrongs;
            public bool sorry;
            /// The shells you have given them.
            public int given;
        }

        public const float FearFar = 26f, FearFor = 7f, RaidFrom = 52f;
        /// For each of the four towns: how many guards there are at first, and when all camps are taken.
        static readonly int[] MostGuards = { 5, 7, 6, 7 }, LeastGuards = { 2, 4, 3, 4 };
        public static readonly string[][] Peaceful = { new[] { "shell", "flower" }, new[] { "cushion" }, new string[0], new string[0] }, Spoils = { new[] { "ember", "trumpet" }, new[] { "cushion" }, new[] { "twin" }, new[] { "horn", "stalks" } };
        /// Who carries what (the chief first, then those on the towers).
        static readonly GunType[][] Guns =
        {
            new[] { GunType.Pistol }, new[] { GunType.Pistol, GunType.Pistol, GunType.Pistol, GunType.Fast, GunType.Pistol },
            new[] { GunType.Shotgun, GunType.Shotgun, GunType.Sniper, GunType.Shotgun }, new[] { GunType.Fast, GunType.Sniper, GunType.Pistol, GunType.Shotgun, GunType.Fast },
        };
        static readonly GunType[] RaidGuns = { GunType.Pistol, GunType.Fast, GunType.Pistol, GunType.Shotgun, GunType.Pistol };

        /// Somebody without a gun. Nobody can hit it.
        public class Folk
        {
            public CreatureBody body;
            public Vector3 at, home;
            public Quaternion turn;
            /// In a hut, and until it dares to come out.
            public bool hidden;
            public float since = 99f, clock, out_, tall;
        }

        public readonly Camps camps;
        readonly WarStageGame game;
        /// Which island's town it is (0: at home).
        public readonly int kind;
        /// These never talk, and shoot whenever they see you.
        public bool Foes => kind >= 2;
        /// They are fighting you now.
        public bool Fights => hostile && (!Foes || post.Fighting || FriendsHere && friends.Fighting);
        public TownWall wall;
        /// What the raiders took from them.
        public string Thing => kind == 0 ? "drum" : "great shell horn";
        public readonly Save save;
        public readonly Vector3 at;
        /// The guards and the chief; and the raiders of the attack (null: there is none).
        public readonly Camp post;
        public Camp raid;
        public Soldier chief;
        public readonly List<Folk> folk = new List<Folk>();
        readonly List<Vector3> doors = new List<Vector3>();
        /// They fight you now. How frightened they are of your gun (they shoot at FearFor).
        public bool hostile;
        public float fear;
        /// The camp they want to be rid of, and the one their drum is in.
        public readonly Camp nearest, holder;
        public Transform drumThere, drumHere;
        public Vector3 drumAt;
        Transform second;
        bool warned, wronged, told, met;
        float calm, wonFor;

        public string Name => save.tribe.name;
        /// Whose the camps here are.
        string Raiders => game.data.war.RaidersOf(kind).who.name;
        public bool Peace => save.state == 1;
        public bool IsBeaten => save.state == 2;
        public bool GivesUp => save.state == 0 && hostile && post.Empty;
        public IEnumerable<Soldier> Armed => (save.state == 0 && raid == null ? post.soldiers : Enumerable.Empty<Soldier>()).Concat(raid != null ? raid.soldiers : Enumerable.Empty<Soldier>()).Concat(FriendsHere ? friends.soldiers : Enumerable.Empty<Soldier>());
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        float Away => Flat(game.player.transform.position - at).magnitude;
        public int GuardsNow => Mathf.Max(LeastGuards[kind], MostGuards[kind] - camps.Taken) - (kind > 0 && game.data.war.isles[kind - 1].repelled ? 1 : 0);

        public Town(Camps c, Vector3 where)
        {
            camps = c;
            game = c.game;
            at = where;
            kind = game.data.war.at;
            save = game.data.war.TownOf(kind);
            Color colour = TribeColours.All[Mathf.Clamp(save.colour, 0, TribeColours.All.Length - 1)];
            var near = c.all.OrderBy(k => Flat(k.at - at).magnitude).ToList();
            nearest = near.FirstOrDefault();
            holder = near.Skip(1).FirstOrDefault() ?? nearest;
            post = new Camp { camps = c, side = Side.Town, index = 9, at = at, looks = save.tribe.design, style = Mathf.Clamp(save.tribe.hut, 0, 3), colour = colour, taken = IsBeaten, raised = IsBeaten ? 1f : 0f, leash = kind switch { 0 => 34f, 1 => 36f, 2 => 70f, _ => 50f }, fights = (Fighter)kind, gifts = Spoils[kind], onFall = Fell, onShot = s => Wronged() };
            post.root = new GameObject("town").transform;
            post.root.SetParent(game.transform, false);
            post.root.position = at;
            Build();
            hostile = Foes && save.state == 0;
            MakeFriends();
        }

        void Build()
        {
            var plot = new Plot(game, at, 2f);
            camps.Fire(post);
            if (kind == 1)
            {
                wall = new TownWall(game, at, plot.home, post.root, post.colour);
                // (The way in stays free.)
                foreach (float far in new[] { 4.5f, 8f, 11.5f, 15f }) plot.used.Add((game.Ground(at + wall.outwards * far), 1.7f));
            }
            if (kind == 2 && plot.Room(12f, 7.4f, 1.9f, 2.4f) is Vector3 big) TownWall.BigGun(camps, post.root, big, Quaternion.LookRotation(Flat(big - at)).eulerAngles.y, post.colour);
            var towers = new List<Vector3>();
            if (kind == 1)
                foreach (float s in new[] { -1f, 1f })
                {
                    // Beside the gate, close behind the wall.
                    float a = wall.turn + s * 24f;
                    var p = game.Ground(at + Quaternion.Euler(0f, a, 0f) * Vector3.forward * (TownWall.Radius - 2.4f));
                    plot.used.Add((p, 2f));
                    towers.Add(TownWall.Tower(camps, post.root, p, a, post.colour));
                }
            else if (kind == 3 && plot.Room(24f, 8.6f, 1.9f, 2.4f) is Vector3 l) towers.Add(TownWall.Tower(camps, post.root, l, Quaternion.LookRotation(Flat(l - at)).eulerAngles.y, post.colour));
            int huts = 0;
            post.from = kind;
            var inside = new List<(Vector3, Vector3)>();
            // (Open on the side you come from.)
            foreach (float turn in new[] { 180f, 125f, 235f, 75f, 285f })
                if (plot.Room(turn, 10.2f, StrangerHuts.Radius + 0.2f, 2.4f) is Vector3 p)
                {
                    var hut = StrangerHuts.Hut(post.style, post.root, post.colour);
                    var to = Flat(at - p).normalized;
                    hut.SetPositionAndRotation(p, Quaternion.LookRotation(to));
                    camps.Block(p, StrangerHuts.Radius, 4f);
                    if (huts++ == 0) VillageTrim.Landmark(hut, post.style, post.colour); else VillageTrim.Yard(hut, post.style, post.colour);
                    doors.Add(game.Ground(p + to * (StrangerHuts.Radius + 0.5f)));
                    inside.Add(camps.Door(p, at));
                }
            camps.Flag(post, plot.Room(40f, 4.2f, 0.3f) ?? at + Vector3.right * 3f);
            camps.Bench(post, plot.Room(-60f, 5.2f, 1f) ?? at + Vector3.left * 5f);
            // (Those with the big guns want none; the best have them all round.)
            foreach (float turn in kind == 2 ? new float[0] : kind == 1 ? new[] { -28f, 28f } : kind == 3 ? new[] { -28f, 28f, 0f, 45f, 90f, 135f, 180f, 225f, 270f, 315f } : new[] { -28f, 28f, 0f, 150f, 210f })
                if (plot.Room(turn, Mathf.Abs(turn) == 28f ? 11.5f : turn == 0f ? 16f : 15f, 1.25f, 3f) is Vector3 p) camps.LowWall(post, p);
            Trimmings.Dress(camps, post, plot, 11.5f, 5, kind > 0, kind != 1);
            game.finder.Changed(at, 24f);

            var stand = plot.Room(170f, 3.4f, 0.7f) ?? game.Ground(at + Vector3.forward * 3f);
            chief = camps.Settle(post, Guns[kind][0], stand, true);
            chief.gunAway = !Foes || IsBeaten;
            Look(chief);
            for (int k = 0; k < (IsBeaten ? 0 : GuardsNow); k++)
            {
                var gun = Guns[kind].Length == 1 ? GunType.Pistol : Guns[kind][1 + k % (Guns[kind].Length - 1)];
                if (k < towers.Count) { Look(camps.Settle(post, gun, towers[k], false, true)); continue; }
                var s = camps.Settle(post, gun, plot.Room(k % 2 == 0 ? -35f - 20f * k : 35f + 20f * k, 6.8f, 0.6f, 2.4f) ?? at, false);
                Look(s);
                // Two of the clever ones go round behind you.
                if (kind == 3 && k - towers.Count < 2) s.flank = (k - towers.Count) * 2 - 1;
            }
            // (Only when it is war.)
            if (!IsBeaten) post.reserve = new Reserve(post, Tough.InTown(kind), inside, () => hostile && save.state == 0);
            for (int k = 0; k < 5; k++)
                if (plot.Room(k * 72f + 30f, 4.4f + k % 2 * 1.4f, 0.6f) is Vector3 p) folk.Add(Person(p, k));
            camps.Tidy(plot);

            drumAt = holder != null ? game.Ground(holder.benchAt + Flat(holder.at - holder.benchAt).normalized * 1.3f + Vector3.Cross(Vector3.up, Flat(holder.at - holder.benchAt)).normalized * 1.5f) : at;
            drumThere = kind == 1 ? Horn(game.transform, post.colour) : Drum(game.transform, post.colour);
            drumThere.position = drumAt;
            drumHere = kind == 1 ? Horn(post.root, post.colour) : Drum(post.root, post.colour);
            drumHere.position = game.Ground(at + Flat(stand - at).normalized * 2.2f + Vector3.Cross(Vector3.up, Flat(stand - at)).normalized * 1.5f);
            // Yours below theirs, when there is peace.
            second = new GameObject("your flag").transform;
            second.SetParent(post.cloth.parent, false);
            second.localPosition = new Vector3(0f, Camps.PoleHigh - 2.15f, 0f);
            second.localScale = Vector3.one * 0.85f;
            Camps.Cloth(second, game.Colour);
            ShowThings();
            if (wall != null && save.state != 0) wall.Stand();
        }

        void Look(Soldier s) => s.PutAt(s.at, Quaternion.LookRotation(Flat(s.leader ? game.startAt - s.at : s.at - at)).eulerAngles.y);

        /// A big drum: a hollow trunk with hide on top.
        static Transform Drum(Transform parent, Color colour)
        {
            var t = new GameObject("drum").transform;
            t.SetParent(parent, false);
            Matrix4x4 Up(float y) => MeshKit.TRS(Vector3.up * y, new Vector3(-90f, 0f, 0f), Vector3.one);
            Camps.Part(t, "drum wood", StrangerHuts.Log, b => { MeshKit.Cone(b, Up(-0.1f), 20, 0.34f, 0.78f, 0.44f); });
            Camps.Part(t, "drum hide", new Color(0.95f, 0.86f, 0.7f), b => MeshKit.Cone(b, Up(0.66f), 20, 0.465f, 0.08f, 0.44f));
            Camps.Part(t, "drum painted band", colour, b => MeshKit.Cone(b, Up(0.22f), 20, 0.405f, 0.16f, 0.43f));
            return t;
        }

        /// A horn made of a big shell, on two forked sticks.
        static Transform Horn(Transform parent, Color colour)
        {
            var t = new GameObject("shell horn").transform;
            t.SetParent(parent, false);
            Vector3 On(float k) { float a = k * 13f, r = 0.36f * (1f - k) * (1f - k) + 0.02f; return new Vector3(Mathf.Cos(a) * r, 0.78f + Mathf.Sin(a) * r, -0.5f + 0.95f * k); }
            Camps.Part(t, "horn stones", new Color(0.98f, 0.84f, 0.74f), b =>
            {
                StrangerHuts.Tube(b, 60, 14, k => On(k), k => Mathf.Lerp(0.3f, 0.02f, Mathf.Pow(k, 0.7f)));
                StrangerHuts.Tube(b, 8, 18, k => new Vector3(0.34f - 0.05f * k, 0.8f + 0.12f * k, -0.45f - 0.4f * k), k => 0.24f + 0.2f * k * k);
            });
            Camps.Part(t, "horn sticks", StrangerHuts.Log, b => { foreach (float z in new[] { -0.35f, 0.3f }) { float y = z < 0f ? 0.5f : 0.7f; StrangerHuts.Stick(b, new Vector3(0f, -0.3f, z), new Vector3(0f, y - 0.15f, z), 0.06f, 0.05f); foreach (float s in new[] { -1f, 1f }) StrangerHuts.Stick(b, new Vector3(0f, y - 0.2f, z), new Vector3(s * 0.24f, y + 0.12f, z), 0.045f, 0.035f); } });
            Camps.Part(t, "horn painted band", colour, b => StrangerHuts.Stick(b, new Vector3(0.32f, 0.84f, -0.55f), new Vector3(0.3f, 0.87f, -0.64f), 0.3f, 0.33f));
            return t;
        }

        Folk Person(Vector3 p, int k)
        {
            var go = new GameObject("person");
            go.transform.SetParent(post.root, false);
            var b = go.AddComponent<CreatureBody>();
            CellAssets.shareTints = true;
            try { b.Build(post.looks); }
            finally { CellAssets.shareTints = false; }
            TribeDress.Put(b, post.style, post.colour);
            b.groundAt = q => Island.Height(q.x, q.z);
            float size = Mathf.Clamp(1.45f / Mathf.Max(0.2f, b.Height), 0.65f, 1.4f);
            go.transform.localScale = Vector3.one * size;
            return new Folk { body = b, at = p, home = p, turn = Quaternion.LookRotation(Flat(at - p) + Vector3.forward * 0.01f), clock = k * 7.3f, tall = b.Height * size };
        }

        void ShowThings()
        {
            drumThere.gameObject.SetActive(!save.drum && save.step < 3 && !IsBeaten);
            drumHere.gameObject.SetActive(save.step >= 3);
            second.gameObject.SetActive(Peace);
        }

        public void Wear(LandLook look)
        {
            look.Wear(at, 9.5f);
            foreach (var d in doors) look.WearPath(at, d, 1.2f, 0.9f);
        }

        // ---------- Afraid, angry, beaten ----------

        /// One guard fewer for every camp you have taken.
        public void Thin()
        {
            while (!Fights && post.reserve?.Busy != true && post.soldiers.Count - 1 > GuardsNow)
            {
                var s = post.soldiers[post.soldiers.Count - 1];
                post.soldiers.Remove(s);
                s.Forget();
                CellAssets.Kill(s.gameObject);
            }
        }

        /// They have had enough: they shoot.
        void Anger()
        {
            if (hostile || save.state != 0) return;
            hostile = true;
            wronged = false;
            told = false;
            fear = 0f;
            StopRaid();
            chief.gunAway = false;
            game.hud?.Quiet();
            foreach (var s in post.soldiers) s.Alarm(game.player.transform.position);
        }

        /// You (or your squad) hurt one of them. That is worse than frightening them.
        public void Wronged()
        {
            if (save.state != 0 || Foes) return;
            Anger();
            if (wronged) return;
            wronged = true;
            save.wrongs++;
            save.sorry = save.wrongs == 1;
            camps.News(save.wrongs == 1 ? $"You attacked the {Name}. They don't want to talk now." : $"You attacked the {Name} again. There will be no peace.");
            game.Save();
        }

        /// What happens when one of them is beaten: the chief doesn't fall over, it gives up.
        bool Fell(Soldier s)
        {
            if (!s.leader) return true;
            s.gunAway = true;
            s.Limp();
            return false;
        }

        public void Beaten()
        {
            if (!GivesUp) return;
            save.state = 2;
            post.taken = true;
            hostile = false;
            camps.News($"The {Name} give up. The town is yours!");
            camps.Give(post.gifts);
            camps.squad.New();
            if (kind == 0) camps.Disband();
            ShowThings();
            AllDone();
            game.Save();
        }

        /// The last of the four towns.
        void AllDone()
        {
            if (game.data.war.AllSettled) camps.News("All four islands are yours, or your friends. There is nobody left to fight!" + (game.Overseas ? " Sail home!" : ""));
        }

        bool toldGate, toldShield, called;

        /// You shot at the gate.
        public void GateHit(bool big)
        {
            Wronged();
            foreach (var s in post.soldiers) if (s.Able) s.Alarm(game.player.transform.position);
            if (big || toldGate) return;
            toldGate = true;
            camps.News("The gate holds against small shots. A shotgun can break it.");
        }

        /// Your shot hit a shield.
        public void ShieldHit(bool knocked)
        {
            if (toldShield || knocked) return;
            toldShield = true;
            camps.News("Shields stop your shots. Go round them, shoot while they reload, or use something heavy.");
        }

        /// The gate: open for friends, and for you without your gun.
        void StepWall(float dt)
        {
            var p = game.player;
            bool inside = wall.Inside(p.transform.position);
            float near = Flat(wall.gate - p.transform.position).magnitude;
            wall.wantOpen = save.state != 0 || raid != null || inside && (wall.wantOpen || !hostile) || !hostile && save.wrongs < 2 && p.gunAway && near < 17f;
            wall.Step(dt);
            if (hostile || save.state != 0 || raid != null || inside || p.gunAway || near > 24f || shut) { if (near > 40f) shut = false; return; }
            shut = true;
            camps.News(save.wrongs > 1 ? "The gate stays shut. Only a shotgun opens it now." : "The gate is shut. Press H to put your gun away, and they will open it.");
        }
        bool shut;

        /// The best ones call those of the nearest camp that isn't yours.
        void CallHelp()
        {
            if (kind != 3 || called || !post.Fighting) return;
            called = true;
            var c = camps.all.Where(k => !k.taken && !k.Empty && !k.Fighting).OrderBy(k => Flat(k.at - at).magnitude).FirstOrDefault();
            if (c == null) return;
            c.helping = true;
            foreach (var s in c.soldiers) if (s.Able) s.Alarm(game.player.transform.position, true);
            camps.News("They call for help! More of them are coming from a camp.", true);
        }

        /// A shot nearby.
        public void Heard(Vector3 from, float loud)
        {
            foreach (var f in folk) if (Flat(from - f.at).magnitude < 45f * loud && f.since > 2f) f.since = 0f;
            if (save.state == 0 && raid == null && !hostile && Flat(from - at).magnitude < Fearful + 6f) fear += 3f;
        }

        /// You were beaten: they are well again, and calm.
        public void Again()
        {
            StopRaid();
            Calm();
            called = came = false;
            fought = 0f;
            FriendsGo();
            foreach (var f in folk) { f.hidden = false; f.at = f.home; f.body.gameObject.SetActive(true); }
        }

        void Calm()
        {
            hostile = Foes && save.state == 0;
            fear = calm = 0f;
            if (wall != null && save.state == 0) wall.Mend();
            if (IsBeaten) return;
            post.Again();
            foreach (var s in post.soldiers) Look(s);
            chief.gunAway = !Foes;
            Thin();
        }

        // ---------- The attack ----------

        public void StartRaid()
        {
            if (raid != null) return;
            raid = new Camp { camps = camps, side = Side.Raiders, raid = true, from = kind, index = 8, at = at, looks = kind == 0 || camps.all.Count == 0 ? post.looks : camps.all[0].looks, style = kind == 0 || camps.all.Count == 0 ? post.style : camps.all[0].style, colour = kind == 0 ? Color.Lerp(post.colour, Color.black, 0.45f) : game.RaiderColour, leash = 95f, gifts = new string[0] };
            raid.root = new GameObject("raid").transform;
            raid.root.SetParent(game.transform, false);
            // From a side where one can walk, not out of the village, and not right behind you.
            var way = new List<Vector3>();
            Vector3 best = at, home = Flat(game.startAt - at).normalized;
            float most = float.MinValue;
            for (int i = 0; i < 24; i++)
            {
                var off = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
                var p = game.Ground(at + off * (RaidFrom - i % 3 * 6f));
                if (!game.finder.Stands(p) || !game.finder.Find(p, at + off * 4f, way)) continue;
                float long_ = 0f;
                var was = p;
                foreach (var w in way) { long_ += Flat(w - was).magnitude; was = w; }
                float good = Flat(p - game.player.transform.position).magnitude * 0.4f - Vector3.Dot(off, home) * 12f - Mathf.Max(0f, long_ - 60f) + (Soldier.Clear(game, p + Vector3.up * 1.4f, at + Vector3.up * 2f) ? 8f : 0f);
                if (good > most) (most, best) = (good, p);
            }
            for (int k = 0; k < RaidGuns.Length; k++)
            {
                var p = game.Ground(best + Quaternion.Euler(0f, k * 90f, 0f) * Vector3.forward * 1.6f);
                var s = camps.Settle(raid, RaidGuns[k], p, k == 0);
                s.PutAt(s.at, Quaternion.LookRotation(Flat(at - s.at)).eulerAngles.y);
                s.Alarm(at, k > 0);
            }
            wonFor = 0f;
            camps.News("Raiders are coming! The mark at the top shows from where.");
        }

        void StopRaid()
        {
            if (raid == null) return;
            foreach (var s in raid.soldiers) s.Forget();
            CellAssets.Kill(raid.root.gameObject);
            raid = null;
        }

        /// Where the raiders are.
        public Vector3 RaidAt
        {
            get
            {
                var up = raid.soldiers.Where(s => s.Able).ToList();
                return up.Count == 0 ? at : up.Aggregate(Vector3.zero, (a, s) => a + s.at) / up.Count;
            }
        }

        void StepRaid(float dt)
        {
            raid.Step(dt, game.player.transform.position);
            // (They go on into the town until they see somebody.)
            foreach (var s in raid.soldiers) if (s.Able && (s.unseen > 2.5f || s.mood < Soldier.Mood.Fight)) s.March(at);
            if (raid.Empty)
            {
                wonFor += dt;
                if (wonFor < 2f) return;
                StopRaid();
                post.Again();
                foreach (var s in post.soldiers) Look(s);
                if (save.sorry) { save.sorry = false; camps.News($"The {Name} have forgiven you."); }
                else save.step = 4;
                camps.News("The raiders are beaten. Talk to the chief!");
                game.Save();
            }
            else if (post.soldiers.All(s => s.leader || !s.Able) && Away > 85f)
            {
                StopRaid();
                post.Again();
                camps.News("The raiders have gone again. Talk to the chief to try once more.");
            }
        }

        // ---------- Every moment ----------

        /// How near you come before they are afraid of your gun.
        float Fearful => kind == 1 ? FearFar + 9f : FearFar;

        public void Step(float dt)
        {
            var p = game.player;
            if (Foes && save.state == 0) CallHelp();
            if (!met && Away < 95f)
            {
                met = true;
                if (save.state == 0 && save.step == 0) camps.News(kind switch
                {
                    0 => $"This is the town of the {Name}. They hate guns: press H to put yours away, and talk to their chief.",
                    1 => $"The {Name} live here, behind a thick wall.",
                    2 => $"The town of the {Name}. One hit of their big guns takes half your health! Move when they glow.",
                    _ => $"The town of the {Name}. They take cover, go round behind you and call for help. Take their camps first.",
                });
            }
            if (wall != null) StepWall(dt);
            if (raid != null) StepRaid(dt);
            if (save.state == 0) StepPeople(dt);
            else if (Away < 130f) foreach (var s in post.soldiers) s.Step(dt);
            StepFriends(dt);
            StepLook(dt);
            if (Away < 110f) foreach (var f in folk) StepFolk(f, dt);

            if (!save.drum && drumThere.gameObject.activeSelf && Flat(drumAt - p.transform.position).magnitude < 60f) game.look.Keep(drumAt, 0.8f);
        }

        void StepPeople(float dt)
        {
            var p = game.player;
            if (Away < 130f)
            {
                foreach (var s in post.soldiers) s.Step(dt);
                post.reserve?.Step(dt);
            }
            if (hostile)
            {
                if (Foes && !post.Empty) return;
                if (post.Empty) { if (!told) { told = true; camps.News($"The {Name} give up. Raise your flag!"); } return; }
                // They calm down when you have gone and nobody looks for you any more.
                calm = Away < 110f && post.soldiers.Any(s => s.Fighting) || Away < 45f || post.reserve?.Next == true ? 0f : calm + dt;
                if (calm > 3f) { Calm(); camps.News(save.wrongs > 1 ? $"The {Name} are quiet again." : $"The {Name} have calmed down."); if (save.wrongs > 1) return; }
                return;
            }
            if (raid != null) { fear = 0f; return; }
            // Do they see your gun?
            bool gun = !p.gunAway && p.Able && Away < Fearful;
            bool seen = gun && post.soldiers.Exists(s => s.Able && Soldier.Clear(game, s.Eye, p.Eye));
            fear = seen || gun && fear > 0f ? fear + dt * (save.wrongs > 1 ? 4f : 1f) : Mathf.Max(0f, fear - dt * 3f);
            if (fear > 0.3f && !warned && (wall == null || wall.Inside(p.transform.position))) { warned = true; camps.News($"The {Name} are afraid of your gun. Press H to put it away.", true); }
            if (Away > Fearful + 10f) warned = false;
            foreach (var s in post.soldiers)
            {
                if (fear > 0.6f && !s.leader && s.mood == Soldier.Mood.Calm) s.Wonder(p.transform.position);
                else if (fear <= 0f && s.mood == Soldier.Mood.Look) s.Rest();
            }
            if (fear > FearFor) { camps.News($"The {Name} shoot at you, because of your gun!", true); Anger(); }
        }

        void StepLook(float dt)
        {
            if (post.flames != null) Firelight.Flicker(post.flames, camps.clock + 5f, 0.7f);
            post.Wave(dt);
            if (Peace) second.localRotation = Quaternion.Euler(0f, 38f + 7f * Mathf.Sin(camps.clock * 1.7f + 8f), 3f * Mathf.Sin(camps.clock * 2.3f));
        }

        void StepFolk(Folk f, float dt)
        {
            f.clock += dt;
            f.since += dt;
            var you = game.player.transform.position;
            bool danger = raid != null || Fights && !post.Empty;
            float pace = 0f;
            var to = f.home;
            if (danger && !f.hidden && doors.Count > 0)
            {
                to = doors.OrderBy(d => Flat(d - f.at).sqrMagnitude).First();
                if (Flat(to - f.at).magnitude < 0.5f) { f.hidden = true; f.out_ = 3f + f.clock % 2f; f.body.gameObject.SetActive(false); }
                pace = 4.2f;
            }
            if (f.hidden)
            {
                f.out_ = danger ? 3f : f.out_ - dt;
                if (f.out_ > 0f) return;
                f.hidden = false;
                f.body.gameObject.SetActive(true);
            }
            if (!danger) pace = 1.5f;
            float left = Flat(to - f.at).magnitude;
            bool goes = left > 0.4f;
            if (goes)
            {
                var step = Flat(to - f.at).normalized * Mathf.Min(pace * dt, left);
                // Round the fire.
                var off = Flat(f.at + step - at);
                if (off.magnitude < 1.3f && off.magnitude > 0.01f) step += Vector3.Cross(Vector3.up, off).normalized * pace * dt + off.normalized * (1.3f - off.magnitude);
                f.at = game.Ground(f.at + step);
                f.turn = Quaternion.RotateTowards(f.turn, Quaternion.LookRotation(Flat(to - f.at) + Vector3.forward * 1e-4f), 360f * dt);
            }
            bool near = !goes && Flat(you - f.at).magnitude < 9f;
            if (near) f.turn = Quaternion.RotateTowards(f.turn, Quaternion.LookRotation(Flat(you - f.at) + Vector3.forward * 1e-4f), 90f * dt);
            float high = f.since < 0.5f ? 0.5f * Mathf.Sin(f.since / 0.5f * Mathf.PI) : Peace && near ? 0.12f * Mathf.Abs(Mathf.Sin(f.clock * 5f)) : 0f;
            f.body.transform.SetPositionAndRotation(f.at + Vector3.up * high, f.turn);
            f.body.airborne = high > 0.02f;
            f.body.lookAt = near ? you + Vector3.up : (Vector3?)null;
            foreach (var e in f.body.eyes) e.wide = f.since < 2.5f || fear > 0.5f ? 22f : 0f;
            f.body.Tick(dt, goes ? pace / f.body.transform.localScale.x : 0f);
            f.body.Animate(f.clock);
        }

        // ---------- Talking ----------

        /// The chief, close by, and willing to talk.
        public bool CanTalk => !Foes && save.state != 2 && !hostile && raid == null && save.wrongs < 2 && Flat(chief.at - game.player.transform.position).magnitude < 4.5f;
        /// The drum lies at your feet.
        public bool AtDrum => drumThere.gameObject.activeSelf && Flat(drumAt - game.player.transform.position).magnitude < 2.2f;

        public void TakeDrum()
        {
            save.drum = true;
            ShowThings();
            camps.News($"This is the {(kind == 0 ? "big drum" : Thing)} of the {Name}. Bring it back to them!");
            game.Save();
        }

        /// What the chief says now, and what comes of it when it has finished.
        public (List<string> lines, Action then) Talk()
        {
            var say = new List<string>();
            void Next(int step) { save.step = step; ShowThings(); game.Save(); }
            if (kind == 1) return TalkBehindWall(Next);
            if (Peace) return (new List<string> { "It is quiet here now, and the children sleep at night.", "Look after yourself. And after our two!" }, null);
            if (!game.player.gunAway) return (new List<string> { "Not with that thing in your hands! Put it away first." }, null);
            if (save.sorry)
            {
                say.Add("You shot at us. Why should we trust you?");
                say.Add("The raiders are coming today. Stand by us, and we will forget it.");
                return (say, StartRaid);
            }
            if (save.step == 0) { say.Add($"You came without your gun in your hands. That is brave. We are the {Name}, and we want no guns here."); }
            if (save.step <= 1)
            {
                if (nearest == null || nearest.taken)
                {
                    say.Add(save.step == 0 ? "You drove the gun lovers out of the camp near us! Now we can sleep." : "The camp is gone! Now we can sleep. Thank you.");
                    if (save.drum) { Drum(say); return (say, () => Next(3)); }
                    AskDrum(say);
                    // (What else they would like, the first time.)
                    if (save.step == 0) say.Add(ShellWords(2));
                    return (say, () => Next(2));
                }
                say.Add(save.step == 0 ? "Some of ours have taken up guns, and don't listen to me any more. All the camps are theirs, and the camp near us shoots all night long. Take it, and we will believe that you mean well." : "They are still in the camp near us. Raise your flag there, and come back.");
                if (save.step == 0) say.Add(ShellWords(1));
                return (say, () => Next(1));
            }
            if (save.step == 2)
            {
                if (!save.drum) { say.Add("Our drum is still in one of their camps. We can't dance without it."); return (say, null); }
                Drum(say);
                return (say, () => Next(3));
            }
            if (save.step == 3)
            {
                say.Add("You are ready? Good. Here they come! Take your gun, just this once.");
                return (say, StartRaid);
            }
            say.Add("You stood by us, and you didn't have to.");
            say.Add("Let there be peace between us. Our people with spears will leave you alone. Two of ours want to go with you, and we have something for your guns.");
            return (say, MakePeace);
        }

        /// The chief of the town with the thick walls: the same three things, in its own words.
        (List<string> lines, Action then) TalkBehindWall(Action<int> next)
        {
            var say = new List<string>();
            void Horn()
            {
                say.Add("Our shell horn! We blow it when somebody comes over the sea. Now we can hear each other again.");
                say.Add($"The {Raiders} are on their way here. Our wall is thick, but not that thick. Will you stand by us? Tell me when you are ready.");
            }
            if (Peace) return (new List<string> { "The gate is open. It has never been open for so long!", "Come in whenever you like. And look after our two." }, null);
            if (!game.player.gunAway) return (new List<string> { "Put that away, or we close the gate." }, null);
            if (save.sorry)
            {
                say.Add("You shot at our wall, and at us. Walls remember.");
                say.Add($"But the {Raiders} are coming, and we could use somebody like you. Stand by us, and we will forget it.");
                return (say, StartRaid);
            }
            if (save.step == 0) say.Add($"No gun in your hands? Then come in. We are the {Name}. Behind these logs nobody has hurt us yet.");
            if (save.step <= 1)
            {
                if (nearest == null || nearest.taken)
                {
                    say.Add("The camp near our wall is gone! We can fetch water again.");
                    if (save.drum) { Horn(); return (say, () => next(3)); }
                    say.Add($"One more thing. The {Raiders} stole our great shell horn. It is in another of their camps. Will you bring it back?");
                    if (save.step == 0) say.Add(ShellWords(2));
                    return (say, () => next(2));
                }
                say.Add(save.step == 0 ? $"But the {Raiders} have a camp near us, and shoot at everybody who goes out for water. Take that camp, and we will trust you." : "They are still in the camp near us. Raise your flag there, and come back.");
                if (save.step == 0) say.Add(ShellWords(1));
                return (say, () => next(1));
            }
            if (save.step == 2)
            {
                if (!save.drum) { say.Add("Our shell horn is still in one of their camps. Without it nobody hears when danger comes."); return (say, null); }
                Horn();
                return (say, () => next(3));
            }
            if (save.step == 3) { say.Add("You are ready? Then we open the gate, and stand before it together. Here they come!"); return (say, StartRaid); }
            say.Add("You stood before our wall, not behind it. We won't forget that.");
            say.Add("Let there be peace between us. Take something for your guns, and two of ours, if you have room for them.");
            return (say, MakePeace);
        }

        static void Drum(List<string> say)
        {
            say.Add("And that is our drum! Listen to that sound!");
            say.Add("They will come for it again, and soon. Will you stand by us? Tell me when you are ready.");
        }

        static void AskDrum(List<string> say) => say.Add("One more thing. They took our big drum when they left us. It is in another of their camps. Will you bring it back?");

        void MakePeace()
        {
            save.state = 1;
            save.step = 4;
            game.noises.Play(Noise.Cheer);
            camps.News($"Peace with the {Name}!");
            camps.Give(Peaceful[kind]);
            camps.squad.Joined();
            camps.LayDown();
            ShowThings();
            AllDone();
            game.Save();
        }

        /// Where there is something to do for it (see ToDo).
        public Vector3 Place => raid != null ? RaidAt : GivesUp ? post.flagAt : save.sorry ? at : save.step == 1 && !nearest.taken ? nearest.at : save.step == 2 && !save.drum ? drumAt : at;

        /// What there is to do here (empty: nothing).
        public string ToDo => save.state != 0 ? "" : raid != null ? "Beat the raiders" : GivesUp ? "Raise your flag in the town" : Foes ? "" : save.wrongs > 1 ? "" : save.sorry ? $"Say sorry to the chief of the {Name}"
            : save.step switch { 0 => "", 1 => nearest.taken ? $"Tell the chief of the {Name}" : $"Take the camp near the {Name}", 2 => save.drum ? $"Bring the {Name} their {Thing}" : $"Find the {Thing} of the {Name}", 3 => $"Tell the chief when you are ready", _ => $"Talk to the chief of the {Name}" };
    }
}

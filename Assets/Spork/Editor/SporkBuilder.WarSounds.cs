using System.Collections.Generic;
using System.Linq;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.Menu;
using Spork.UI;
using Spork.WarStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    public static partial class SporkBuilder
    {
        /// Check: the war stage's sounds. Every picked one is there, with real sound in it, and quiet; each plays at its moment, in
        /// the story and outside, and in the end all of them have; what is far away is soft; never too many at once; the loops start
        /// and stop.
        [MenuItem("Spork/Check War Sounds")]
        public static void CheckWarSounds()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 60f;
            float volume = GameSettings.Effects;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                AutoSave.On = false;
                Random.InitState(3);
                var heard = new HashSet<Noise>();
                WarStageGame war = null;
                WarSounds s = null;
                FirstPerson p = null;
                int most = 0;
                float loudest = 0f;
                void Watch()
                {
                    most = Mathf.Max(most, s.voices.Count(s.Plays));
                    foreach (var v in s.voices) if (s.Plays(v)) loudest = Mathf.Max(loudest, v.source.volume);
                }
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) { if (p != null) p.health = 100f; war.Step(dt); Watch(); } }
                // How many more of this one play while that happens.
                int More(Noise n, System.Action what) { int k = s.Played(n); what(); return s.Played(n) - k; }
                // (Also when its scene is gone already.)
                void Note() { if (s is not null) foreach (var n in s.played.Keys) heard.Add(n); }
                void Use(WarStageGame w) { Note(); war = w; s = w.noises; p = w.player; }
                bool Off(WarSounds.Loop l) => l.now == 0f && !l.on;

                // ---------- The discovery ----------
                Use(OpenWarStage());
                foreach (var (n, c) in s.clips)
                {
                    var d = new float[c == null ? 1 : c.samples * c.channels];
                    if (c != null) c.GetData(d, 0);
                    float peak = d.Max(x => Mathf.Abs(x));
                    Expect($"{n} is there, with real sound in it ({(c == null ? 0f : c.length):0.0} s), and quiet", c != null && c.channels == 1 && Loudness(c) > 0.005f && peak < 0.8f && WarSounds.VolumeOf(n) * peak < 0.4f);
                }
                foreach (var l in new[] { s.air, s.sail, s.volcano, s.fire })
                {
                    var d = new float[l.source.clip.samples];
                    l.source.clip.GetData(d, 0);
                    // (Where it begins again there is no click.)
                    float step = 0f;
                    for (int i = 1; i < d.Length; i++) step = Mathf.Max(step, Mathf.Abs(d[i] - d[i - 1]));
                    Expect($"{l.source.clip.name} goes round without a click", l.source.loop && Mathf.Abs(d[0] - d[d.Length - 1]) <= step);
                }
                var show = war.discovery;
                void Until(Discovery.Phase f) { for (float t = 0f; t < 14f && show.phase != f; t += dt) { show.Step(dt, false); s.Step(dt); Watch(); } }
                Until(Discovery.Phase.Blast);
                Expect($"the rocks: a sound for every bang ({s.Played(Noise.Rocks)})", s.Played(Noise.Rocks) == Discovery.Bangs.Length);
                Expect("the powder fizzes, and nothing has gone off yet", s.Played(Noise.Fizz) >= 1 && s.Played(Noise.Boom) == 0);
                Until(Discovery.Phase.Black);
                Expect($"it fizzes until it goes off, once ({s.Played(Noise.Fizz)} times {s.clips[Noise.Fizz].length:0.0} s)", s.Played(Noise.Fizz) == 3 && s.Played(Noise.Boom) == 1);
                Until(Discovery.Phase.Card);
                Expect("the chief coughs and has its idea", s.Played(Noise.Cough) == 1 && s.Played(Noise.Idea) == 1);
                Expect("in the hut there is no wind, sail, volcano or fire", new[] { s.air, s.sail, s.volcano, s.fire }.All(Off));
                Use(OpenWarStage());
                show = war.discovery;
                Until(Discovery.Phase.Blast);
                bool fizzed = s.voices.Any(s.Plays);
                for (float t = 0f; t < 4f && show.phase != Discovery.Phase.Card; t += dt) show.Step(dt, true);
                Expect("skipped, it is quiet at once", fizzed && show.phase == Discovery.Phase.Card && !s.voices.Any(s.Plays) && s.Played(Noise.Boom) + s.Played(Noise.Idea) <= 1);

                // ---------- The gun maker and the story ----------
                var data = WarStageGame.OnItsOwn(0);
                data.war.discovered = data.war.story = true;
                data.war.GunOf(GunType.Pistol);
                data.war.guns[0] = GunDesign.Ready(GunType.Pistol, Color.white);
                StageHandoff.StoreWar(data, true);
                Use(StartStage<WarStageGame>(WarScenePath));
                float sails = 0f;
                for (float t = 0f; t < 90f && war.story != null; t += dt)
                {
                    war.story.Step(dt, false);
                    s.Step(dt);
                    Watch();
                    if (war.story != null && war.story.shot == SailingStory.Shot.Sea) sails = s.sail.now;
                }
                Expect($"in the story you hear the rafts sail ({sails:0.00}), and they cheer and shoot for joy", sails > 0.3f && s.Played(Noise.Cheer) >= 1 && s.Played(Noise.Pistol) + s.Played(Noise.Fast) + s.Played(Noise.Shotgun) + s.Played(Noise.Sniper) > 3);

                // ---------- Outside, at home ----------
                Use(OpenOutside());
                war.camps.squad.StayHome();
                war.camps.Disband();
                Run(2f);
                Expect($"outside there is the air, very soft ({s.air.now:0.00}), and no sail or volcano", s.air.on && s.air.now > 0.2f && s.air.now <= 0.25f && Off(s.sail) && Off(s.volcano));
                p.Stand(war.Ground(war.fireAt + Vector3.right * 2.5f), 0f);
                Run(2f);
                Expect("the campfire crackles beside you", s.fire.on && s.fire.now > 0.15f);
                p.Stand(war.Ground(war.fireAt + Vector3.right * 40f), 0f);
                Run(2f);
                Expect("and not from far away", Off(s.fire));

                war.OpenMaker();
                Run(2f);
                Expect("at the workbench there is no air", Off(s.air));
                war.maker.Choose(GunType.Pistol);
                Expect("putting a part on clicks", More(Noise.Part, () => { if (!war.maker.Put(GunParts.All.First(x => war.data.war.gunParts.Contains(x.id) || GunDesign.Ready(GunType.Pistol, Color.white).parts.Exists(y => y.id == x.id)))) fails++; s.Step(dt); }) == 1);
                war.data.war.guns[0] = GunDesign.Ready(GunType.Pistol, Color.white);
                war.maker.Finish();

                // Each gun has its own sound.
                void Carry(GunType t) { war.data.war.carried = (int)t; war.data.war.guns[(int)t] = GunDesign.Ready(t, Color.white); war.shooting.SetGun(war.data.war.Gun); p.gunAway = false; }
                void Pull() { p.shootPressed = true; war.Step(dt); Watch(); }
                p.Stand(war.startAt, war.startFacing);
                foreach (var (t, n) in new[] { (GunType.Pistol, Noise.Pistol), (GunType.Fast, Noise.Fast), (GunType.Shotgun, Noise.Shotgun), (GunType.Sniper, Noise.Sniper) })
                {
                    Carry(t);
                    p.pitch = -80f;
                    Expect($"a shot of the {GunDesign.NameOf(t).ToLowerInvariant()}", More(n, Pull) == 1);
                    Run(0.4f);
                }
                Carry(GunType.Pistol);
                int before = s.Played(Noise.Hitdirt) + s.Played(Noise.Hitwood);
                p.pitch = -80f;
                Pull();
                Expect("into the sky it hits nothing", s.Played(Noise.Hitdirt) + s.Played(Noise.Hitwood) == before);
                war.shooting.left = 0;
                war.shooting.since = 0f;
                Expect("the trigger clicks when there is nothing left", More(Noise.Empty, Pull) == 1 && More(Noise.Reload, () => Run(0.5f)) == 1);
                Run(3f);
                Expect("loaded again, it doesn't", war.shooting.left == war.shooting.n.shots && More(Noise.Empty, Pull) == 0);
                Run(0.5f);
                // (Straight down before your feet.)
                p.pitch = 75f;
                Expect("the ground", More(Noise.Hitdirt, Pull) == 1);
                Run(0.5f);
                var trunk = war.island.obstacles.Where(o => o.tree).OrderBy(o => (new Vector3(o.at.x, p.transform.position.y, o.at.y) - p.transform.position).sqrMagnitude).First();
                var by = war.Ground(new Vector3(trunk.at.x, 0f, trunk.at.y));
                StandOff(war, by, trunk.radius + 1.6f);
                p.Stand(war.Ground(by + Flat(p.transform.position - by).normalized * (trunk.radius + 1.6f)), 0f);
                LookAt(war, by + Vector3.up);
                Expect("a trunk", More(Noise.Hitwood, Pull) == 1);
                Run(0.5f);
                var jar = war.Targets.First(t => t.kind == RangeTarget.Kind.Jar);
                p.Stand(war.Ground(jar.at + Flat(war.startAt - jar.at).normalized * 3f), 0f);
                Expect("a jar", More(Noise.Jar, () => { if (!jar.Hit(20f, p.transform.position, jar.Middle)) fails++; }) == 1);

                // The others.
                var camp = war.camps.all[0];
                var one = camp.soldiers.First(x => !x.leader);
                StandOff(war, one.at, 9f);
                war.Step(dt);
                Expect("they shout when they see you", More(Noise.Alarm, () => one.Alarm(p.transform.position)) == 1);
                Expect("a yelp when you hit one", More(Noise.Enemyhit, () => one.Hit(5f, p.transform.position, one.Middle)) == 1);
                Expect("another sound when they are beaten, and no yelp", More(Noise.Enemyhit, () => { if (More(Noise.Faint, () => one.Hit(999f, p.transform.position, one.Middle)) != 1) fails++; }) == 0);
                Run(0.2f);
                Expect("they hit you", More(Noise.Youhit, () => p.Hurt(5f, one.at)) == 1);
                int guns = s.Played(Noise.Pistol) + s.Played(Noise.Fast) + s.Played(Noise.Shotgun) + s.Played(Noise.Sniper);
                Run(8f);
                Expect("you hear them shoot", s.Played(Noise.Pistol) + s.Played(Noise.Fast) + s.Played(Noise.Shotgun) + s.Played(Noise.Sniper) > guns);
                var other = camp.soldiers.First(x => !x.leader && x.Standing);
                other.Again();
                StandOff(war, other.at, other.Wide + 1.2f);
                LookAt(war, other.Middle);
                Expect("your punch", More(Noise.Punch, () => { p.punchPressed = true; Run(0.3f); }) == 1);
                var spear = new ThrownSpear(war.camps, other, p.Eye + Vector3.forward * 5f, war.Ground(p.transform.position + Vector3.forward * 2f), 1f);
                Expect("a spear flies", s.Played(Noise.Throw) == 1);
                Expect("and sticks in the ground", More(Noise.Stick, () => { for (int i = 0; i < 240 && spear.stuck < 0f && !spear.Gone; i++) spear.Step(dt); }) == (spear.hit == null ? 1 : 0) && spear.hit == null);
                spear.End();

                // A camp turns yours.
                foreach (var x in camp.soldiers) x.Hit(9999f, p.transform.position, x.Middle);
                camp.reserve.Off();
                Run(Soldier.DownFor + 0.3f);
                p.Stand(war.Ground(camp.flagAt + Vector3.forward * 1.2f), 0f);
                p.usePressed = true;
                war.Step(dt);
                Expect("your flag goes up, and then a little tune", war.view != null && More(Noise.Flag, () => Run(1f)) == 1 && s.Played(Noise.Won) == 0 && More(Noise.Won, () => Run(2f)) == 1);
                PassView(war);

                // Far away, and how many at once.
                var cam = war.cam.transform;
                Expect("softer from far away, and not heard from very far", s.Hear(cam.position + Vector3.right * 5f, 90f) == 1f && s.Hear(cam.position + Vector3.right * 45f, 90f) < 0.5f && More(Noise.Pistol, () => { s.Step(1f); s.Play(Noise.Pistol, cam.position + Vector3.right * 120f); }) == 0);
                s.Step(1f);
                s.Play(Noise.Pistol, cam.position + cam.right * 12f);
                Expect("from the right it comes from the right", s.voices.Last(v => s.Plays(v) && v.noise == Noise.Pistol).source.panStereo > 0.4f);
                for (int i = 0; i < 60; i++) { s.Step(0.061f); s.Play(Noise.Flag, cam.position + Vector3.right * i * 0.3f); Watch(); }
                Expect("never too many at once", s.voices.Count <= WarSounds.MostAtOnce);

                // By the sea.
                p.Stand(war.boat.beach, 0f);
                p.gunAway = true;
                int waters = s.waters;
                Expect("by the sea the water laps, and gulls cry now and then", More(Noise.Gulls, () => Run(40f)) is >= 1 and <= 5 && s.waters > waters + 4);
                float was = s.air.source.volume;
                GameSettings.SetEffects(0.5f);
                Run(0.1f);
                Expect("the effects volume counts", Mathf.Abs(s.air.source.volume - was * 0.5f / volume) < 0.01f);
                GameSettings.SetEffects(volume);

                // ---------- Over the sea ----------
                war.boat.Leave(1);
                Run(1.5f);
                Expect("on the boat you hear the sail", s.sail.on && s.sail.now > 0.3f);
                Use(OpenAbroad(1));
                war.camps.squad.StayHome();
                var town = war.camps.town;
                StandBeforeGate(war, 5f);
                Run(0.3f);
                foreach (var x in town.post.soldiers) x.gunAway = false;
                var shielded = town.post.soldiers.First(x => !x.perch && !x.leader);
                shielded.PutAt(shielded.at, 0f);
                Expect("a shield", More(Noise.Shield, () => shielded.Hit(5f, shielded.at + Vector3.forward * 8f, shielded.Middle)) == 1);
                Carry(GunType.Shotgun);
                Expect("the gate breaks, once", More(Noise.Gate, () => { for (int i = 0; i < 60; i++) { town.wall.Hit(60f, p.transform.position, town.wall.gate); s.Step(0.1f); } }) == 1);

                Use(OpenAbroad(2));
                war.camps.squad.StayHome();
                town = war.camps.town;
                Run(1f);
                float crater = Vector3.Distance(p.transform.position, new Vector3(Island.VolcanoSpot.x, 0f, Island.VolcanoSpot.y));
                bool far = s.volcano.want < WarSounds.VolumeOf(Noise.Volcano);
                p.Stand(war.Ground(new Vector3(Island.VolcanoSpot.x, 0f, Island.VolcanoSpot.y) + Vector3.right * 45f), 0f);
                Run(2f);
                Expect($"the volcano rumbles near by ({s.volcano.now:0.00}; the beach is {crater:0} m away)", far && s.volcano.on && s.volcano.now > 0.15f);
                var big = town.post.soldiers.First(x => !x.leader && x.Kind == Fighter.Big);
                StandOff(war, big.at, 10f);
                big.Alarm(p.transform.position);
                Expect("the big guns have a sound of their own", More(Noise.Biggun, () => Run(15f)) > 1);
                town.post.reserve.Off();
                foreach (var x in town.post.soldiers) for (int i = 0; i < 12 && x.Able; i++) x.Hit(60f, p.transform.position, x.Middle);
                Run(1f);
                p.Stand(town.post.flagAt + Vector3.right * 1.2f, 0f);
                p.usePressed = true;
                war.Step(dt);
                Expect("a town that is won: they cheer", war.view != null && More(Noise.Cheer, () => Run(3.5f)) == 1);
                Note();

                var never = System.Enum.GetValues(typeof(Noise)).Cast<Noise>().Where(n => !heard.Contains(n) && n is not (Noise.Air or Noise.Sail or Noise.Volcano)).ToList();
                Expect($"every one of the picked sounds was heard{(never.Count > 0 ? ", but not: " + string.Join(", ", never) : "")}", never.Count == 0);
                Expect($"never more than {most} at once, and none louder than {loudest:0.00}", most <= WarSounds.MostAtOnce && loudest <= 0.5f);
            }
            finally { GameSettings.SetEffects(volume); AutoSave.On = true; SaveGame.pathOverride = null; Island.Use(0); }
            Debug.Log(fails == 0 ? "[Spork] war sounds check PASSED" : $"[Spork] war sounds check FAILED x{fails}");
        }
    }
}

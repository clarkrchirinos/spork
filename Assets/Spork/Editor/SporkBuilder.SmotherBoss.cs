using System.Collections.Generic;
using System.Linq;
using Spork.SpaceStage;
using Spork.UI;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The last fight of the space stage: the great flower.
    public static partial class SporkBuilder
    {
        /// Steps so far that way, without leaving the air if it is in the middle of a jump.
        static void Aside(Visit v, Vector3 way, float pace)
        {
            var p = v.player;
            var at = p.transform.position;
            float step = p.MaxSpeed * pace * Beat;
            var to = at;
            // (Round a rock, as anybody would, and not against it.)
            foreach (float turn in new[] { 0f, 40f, -40f, 80f, -80f, 120f, -120f })
            {
                to = v.site.Move(at, at + Quaternion.Euler(0f, turn, 0f) * way.normalized * step, 0.4f, false);
                if (new Vector2(to.x - at.x, to.z - at.z).magnitude > step * 0.5f) break;
            }
            if (p.grounded) PutFeet(v, to); else p.transform.position = new Vector3(to.x, at.y, to.z);
        }
        /// A pretend player fights the giant: burns arms and heart with the lance, and gets out of the way of what it is shown. Until it is out, or you sink down. So many seconds.
        static float Duel(Visit v, float most, System.Action look = null)
        {
            var g = v.game;
            var x = v.explore;
            var s = x.smother;
            var b = (SmotherBoss)s.boss;
            float t = 0f;
            float Far() { var o = v.player.transform.position - s.knot.at; o.y = 0f; return o.magnitude; }
            if (Far() > 17f) GoTo(v, s.knot.at, 90f, () => x.faint > 0f || Far() < 14f, 0.9f);
            if (!x.arms.drawn) x.arms.Take(Weapon.Lance);
            bool cool = false;
            for (; t < most && !s.done && x.faint <= 0f; t += Beat)
            {
                var at = v.player.transform.position;
                var bud = b.sprouts.Where(f => f.There && (f.at - at).magnitude < 5f).OrderBy(f => (f.at - at).sqrMagnitude).FirstOrDefault();
                ITarget prey = b.Gapes ? s.knot : bud != null && !b.Bare ? bud : b.On && !b.Bare ? b.arms.Where(a => a.There).OrderBy(a => a.does == SmotherBoss.Does.Lies ? 0 : 1).ThenBy(a => (a.Middle - at).sqrMagnitude).FirstOrDefault() : s.knot;
                var near = x.beasts.all.Where(o => o.There && o.kind.fierce && (o.At - at).magnitude < 6f).OrderBy(o => (o.At - at).sqrMagnitude).FirstOrDefault();
                if (near != null && !b.Bare) prey = near;
                if (prey != null) LookAt(v, prey.Middle);
                cool = x.arms.heat > 0.93f || cool && x.arms.heat > 0.3f;
                x.arms.held = prey != null && !cool;
                var flee = b.Danger(at, out bool jump);
                if (jump && v.player.grounded) v.player.jumpPressed = true;
                var light = v.player.health < 0.7f ? b.gifts.OrderBy(o => (o.at - at).sqrMagnitude).FirstOrDefault() : null;
                if (flee is Vector3 f) Aside(v, f, 1f);
                else if (light != null && v.player.grounded) Aside(v, light.at - at, 0.9f);
                else if (v.player.grounded && Far() > 15f) Aside(v, s.knot.at - at, 0.8f);
                else if (v.player.grounded && Far() < 11f && !b.Bare) Aside(v, at - s.knot.at, 0.8f);
                g.Step(Beat);
                look?.Invoke();
            }
            x.arms.held = false;
            return t;
        }

        /// Check: fifty feet high; it wakes when its roots are burnt; its head is shut until its arms are gone; everything it does hurts whoever stands still and
        /// nobody who gets out of the way; three rounds; sinking down keeps its strength where it was; and when its heart is out all of it falls.
        [MenuItem("Spork/Check Boss")]
        public static void CheckBoss()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] boss: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                Beasts.tame = true;
                var v = Taken(Try(1, 5, 6301), 5, true);
                var g = v.game;
                var x = v.explore;
                var s = x.smother;
                var b = (SmotherBoss)s.boss;
                g.hud.lessons.End();
                g.sounds.heard = new List<string>();
                Vector3 At(float far) { var o = v.site.rampFoot - s.knot.at; o.y = 0f; return s.knot.at + o.normalized * far; }
                Beasts.tame = false;
                PutFeet(v, At(20f));
                Wait(v, 0.5f);
                Say(b.state == SmotherBoss.State.Sleeps, "as long as its roots stand, it sleeps");
                foreach (var r in s.roots) r.Hit(99f, x.You, Weapon.Lance);
                // (The wardens are another check's.)
                s.knot.guards = 0;
                foreach (var r in s.roots) r.guards = 0;
                foreach (var w in s.wardens) w.Fall();
                b.still = true;
                PutFeet(v, At(60f));
                Wait(v, 7f);
                Say(b.state == SmotherBoss.State.Sleeps && b.dread > 0.2f && v.sky.dread > 0.2f && b.thumped > 1 && v.player.health > 0.99f, $"on your way to it the day goes dark ({b.dread:0%}), and the ground thumps ({b.thumped} times)");
                PutFeet(v, At(20f));
                Wait(v, 0.2f);
                Say(b.state == SmotherBoss.State.Rises && b.Scene && !x.CanAct, "its roots are burnt and you are near: it rumbles, and you can only watch");
                var stood = v.player.transform.position;
                bool early = false, silent = false, card = false, inside = false;
                for (float t = 0.2f; t < SmotherBoss.Named - 0.2f; t += Beat) { v.player.move = Vector2.up; g.Step(Beat); early |= g.hud.giant_.alpha > 0f; silent |= b.Hush == 2 && g.sounds.all.All(o => o.want == 0f); card |= g.hud.card_.alpha > 0.99f && g.hud.cardName.text == "THE SMOTHER"; var c = g.cam.transform.position; inside |= c.y < v.site.land.Height(c.x, c.z) + 0.3f; }
                Say(silent && card && !inside, "silence before it comes, and then its name, big: " + g.hud.cardUnder.text + " The view is never in the ground");
                Say(b.Left == 4 && b.Tall > 13f && g.sounds.heard.Contains("Burst") && g.sounds.heard.Contains("Warden"), $"it has burst out of the ground, {b.Tall:0.0} m high, with {b.Left} arms, and roars");
                Say(b.Seen, "its trunk, its mouth and all its petals are to be seen");
                Wait(v, 1.6f);
                Say(!early && g.hud.giant_.alpha > 0.9f && g.hud.giantName.text == "The Smother" && g.hud.events.Seen < 0.01f, $"then its bar appears: {g.hud.giantName.text}, {g.hud.giantStage.text}");
                Say((v.player.transform.position - stood).magnitude < 0.5f && v.player.health > 0.99f, $"nothing happened to you meanwhile: {(v.player.transform.position - stood).magnitude:0.00} m away, {v.player.health:0%} left");
                Wait(v, 3f);
                Say(!b.Scene && x.CanAct && v.cam.follow && g.hud.events.Seen > 0.99f, "then the view is behind you again, and it begins");
                float tall = 0f;
                for (int i = 0; i < 100; i++) { g.Step(Beat); tall = Mathf.Max(tall, b.Tall); }
                Say(tall > 14.4f && tall < 16.8f, $"it is {tall:0.0} m high, {tall * 3.28f:0} feet");
                Say(b.Left == 4 && b.state == SmotherBoss.State.Fights, $"{b.Left} arms. {g.hud.goal.text}: {g.hud.goalWay.text}");
                Wait(v, 1f);
                Say(g.hud.giant_.alpha > 0.9f, "a bar shows how much of it is left");
                Say(g.sounds.Of("Fight", true).want > 0f, "the music of a fight");
                float whole = s.knot.health;
                s.knot.Hit(9f, x.You, Weapon.Lance);
                Say(s.knot.Shut && s.knot.health == whole, "its mouth is shut: nothing burns there");

                // Each of its attacks by itself: standing still, and getting out of the way.
                foreach (var (what, name, far) in new[] { ('V', "vines", 12f), ('P', "a pound", 12f), ('D', "two pounds", 12f), ('L', "the laser", 12f), ('X', "two lasers", 12f), ('G', "a snatch", 12f), ('S', "a sweep", 12f), ('W', "a sweep there and back", 12f), ('B', "seeds", 12f), ('Q', "petals", 12f), ('I', "its breath", 12f) })
                    foreach (bool flees in new[] { false, true })
                    {
                        float least = 1f;
                        int jumps = v.player.jumps;
                        for (int k = 0; k < 4; k++)
                        {
                            Wait(v, 5.4f);
                            b.Tidy();
                            PutFeet(v, At(far));
                            v.player.health = 1f;
                            b.Do(what, v.player.transform.position);
                            for (float t = 0f; t < 5.8f; t += Beat)
                            {
                                if (flees)
                                {
                                    var f = b.Danger(v.player.transform.position, out bool jump);
                                    if (jump && v.player.grounded) v.player.jumpPressed = true;
                                    if (f.HasValue) Aside(v, f.Value, 0.9f);
                                }
                                g.Step(Beat);
                                least = Mathf.Min(least, v.player.health);
                            }
                        }
                        Say(flees ? least > 0.99f : least < 0.95f && least > 0.4f, $"{name}: {(flees ? "who gets out of the way" : "who stands still")} keeps {least:0%}{(v.player.jumps > jumps ? $", with {v.player.jumps - jumps} jumps" : "")}");
                    }
                v.player.health = 1f;
                // In its hand: up into the air; and whoever burns the bulb gets away unhurt.
                Wait(v, 5f);
                PutFeet(v, At(12f));
                b.Do('G', v.player.transform.position);
                float high = 0f;
                for (float t = 0f; t < 3.4f; t += Beat) { g.Step(Beat); high = Mathf.Max(high, v.player.transform.position.y - v.player.GroundY); }
                Say(b.holder != null && high > 5f, $"it lifts you {high:0.0} m high. {g.hud.goalWay.text}");
                b.holder?.Hit(3f, x.You, Weapon.Lance);
                Wait(v, 3f);
                Say(b.holder == null && v.player.grounded && v.player.health > 0.99f, "whoever burns the bulb that holds them falls down unhurt");
                Wait(v, 3f);

                // It breathes in: whoever shoots into its mouth makes it choke, and its arms fall down. Its heart is not hurt by that.
                b.Tidy();
                PutFeet(v, At(13f));
                b.Do('I', v.player.transform.position);
                Wait(v, 1.4f);
                float heart = s.knot.health;
                Say(b.Gapes, "it breathes in: " + g.hud.goalWay.text);
                s.knot.Hit(SmotherBoss.Chokes, x.You, Weapon.Lance);
                g.Step(Beat);
                Say(!b.Inhales && s.knot.health == heart && b.arms.Count(a => a.does == SmotherBoss.Does.Lies) == 4, "shot into its mouth it chokes, and its four arms lie there");
                Wait(v, 7f);
                // Little flowers: one short burst is enough.
                PutFeet(v, At(13f));
                b.Do('B', v.player.transform.position);
                for (float t = 0f; t < 3f; t += Beat) { v.player.health = 1f; g.Step(Beat); }
                int grew = b.sprouts.Count(f => f.There);
                foreach (var f in b.sprouts.Where(f => f.There).ToList()) f.Hit(1f, x.You, Weapon.Lance);
                Say(grew == 4 && !b.sprouts.Any(f => f.There) && x.Targets().Contains(b.sprouts[0]), $"{grew} flowers with teeth grew, and all are burnt");
                // A burnt bulb leaves a light that heals.
                b.Tidy();
                b.arms.First(a => a.There).Hit(99f, x.You, Weapon.Lance);
                g.Step(Beat);
                v.player.health = 0.5f;
                if (b.gifts.Count > 0) PutFeet(v, b.gifts[0].at);
                Wait(v, 0.8f);
                Say(b.gifts.Count == 0 && v.player.health > 0.69f, $"a burnt bulb leaves a light, and it does you good ({v.player.health:0%})");
                Say(b.Wild > 0.3f, $"with three arms left it is wilder ({b.Wild:0%})");
                v.player.health = 1f;

                // The first round by hand.
                foreach (var a in b.arms.Where(a => a.There).ToList()) a.Hit(99f, x.You, Weapon.Lance);
                Say(b.Left == 0 && b.state == SmotherBoss.State.Sinks, "all its arms are burnt. " + g.hud.goalWay.text);
                Wait(v, 3f);
                Say(b.Bare && !s.knot.Shut && s.knot.Middle.y < v.site.HeightAt(s.knot.Middle.x, s.knot.Middle.z) + 6f, $"its mouth is down and open, its heart {s.knot.Middle.y - v.site.HeightAt(s.knot.Middle.x, s.knot.Middle.z):0.0} m over the ground");
                // (Even if a new strand comes meanwhile.)
                s.knot.Hit(999f, x.You, Weapon.Lance);
                Say(b.round == 1 && Mathf.Abs(b.Health - 2f / 3f) < 0.01f && !s.done, $"however hard one hits, a round takes a third ({b.Health:0%} left)");
                Wait(v, 5f);
                Say(b.Left == 5, $"second round: {b.Left} arms");
                // Leaving the heart alone. (Its new wardens are another check's.)
                foreach (var w in s.wardens) w.Fall();
                v.player.health = 1f;
                foreach (var a in b.arms.Where(a => a.There).ToList()) a.Hit(99f, x.You, Weapon.Lance);
                Wait(v, SmotherBoss.StaysOpen + 5f);
                Say(b.round == 1 && b.Left == 2 && b.state == SmotherBoss.State.Fights, $"left alone it shuts again, with {b.Left} new arms ({b.state}, you have {v.player.health:0%})");
                // Sinking down.
                float was = b.Health;
                v.player.health = 0f;
                Wait(v, 3f);
                Say(x.faint <= 0f && b.Health == was && b.Left == 5 && b.round == 1 && (v.player.transform.position - v.site.rampFoot).magnitude < 6f, $"you sink down and wake in your ship: it has {b.Health:0%} and {b.Left} arms");
                Wait(v, 2f);
                b.still = false;

                // And now a whole fight.
                v = Taken(Try(1, 11, 6301), 5, true);
                (g, x, s, b) = (v.game, v.explore, v.explore.smother, (SmotherBoss)v.explore.smother.boss);
                g.hud.lessons.End();
                foreach (var r in s.roots) { r.guards = 0; r.Hit(99f, x.You, Weapon.Lance); }
                s.knot.guards = 0;
                int sank = 0, odd = 0;
                var sunk = new List<string>();
                string wrong = "";
                float took = 0f, low = 1f;
                var saw = new HashSet<SmotherBoss.Does>();
                var rounds = new HashSet<int>();
                for (int i = 0; i < 5 && !s.done; i++)
                {
                    took += Duel(v, 400f, () =>
                    {
                        rounds.Add(b.round);
                        low = Mathf.Min(low, v.player.health);
                        foreach (var a in b.arms)
                        {
                            saw.Add(a.does);
                            if (a.does != SmotherBoss.Does.Hidden && a.at.Any(p => float.IsNaN(p.x + p.y + p.z) || p.y < v.site.land.Height(p.x, p.z) - 0.6f || (p - s.knot.at).magnitude > 30f)) { odd++; var far = a.at.OrderByDescending(p => (p - s.knot.at).magnitude).First(); wrong = $"{a.does}, {(far - s.knot.at).magnitude:0.0} m away, {a.at.Min(p => p.y - v.site.land.Height(p.x, p.z)):0.0} m over the ground"; }
                        }
                    });
                    if (s.done) break;
                    sank++;
                    sunk.Add($"stage {b.round + 1} after {took:0} s");
                    Wait(v, 3f);
                }
                Say(s.done && g.smother.Beaten && rounds.Count == 3, $"a pretend player beats it in {took:0} seconds, in {rounds.Count} rounds, sinks down {sank} times (health at least {low:0%}); {s.wardens.Count} wardens came");
                Debug.Log("[Spork] boss: NOTE what hurt it: " + string.Join(", ", b.hurts.Select(h => $"{h.Key} {h.Value:0.00}")) + "; sank at " + string.Join(", ", sunk));
                Say(took > 260f && took < 340f, $"it takes about five minutes ({took:0} seconds)");
                Say(odd == 0, $"its arms never go through the ground nor too far ({odd}{(odd > 0 ? ": " + wrong : "")})");
                Say(new[] { SmotherBoss.Does.Rears, SmotherBoss.Does.Lies, SmotherBoss.Does.Shoots, SmotherBoss.Does.Grabs, SmotherBoss.Does.Withers, SmotherBoss.Does.Sweeps }.All(saw.Contains), "it did: " + string.Join(", ", saw));
                Say(b.state == SmotherBoss.State.Dies && g.sounds.ending, "its heart is out, and the ending is played");
                Wait(v, 14f);
                Say(Settle(g) && g.visit?.explore.smother == null && !g.hud.goal.text.Contains("heart"), "then nothing of it is left: " + g.hud.goal.text);

                // The word to try it out.
                g = OpenSpaceStage(null, Pilot("arms"));
                var h = g.smother.TryBoss();
                Say(h != null && !g.smother.Closed && g.smother.Heart == h.key && g.worlds.Plan(h.key).core && g.smother.Holds.Count(o => g.worlds.Plan(o.key).core) == 1, "the word \"boss\" brings its heart to the nearest world");
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Beasts.tame = false;
            Debug.Log("[Spork] boss check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: smombies groan, each by itself; the more there are near you, the more often; none far away; and one that falls is heard.
        [MenuItem("Spork/Check Groans")]
        public static void CheckGroans()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] groans: " + (ok ? "ok    " : "WRONG ") + what); }
            Beasts.tame = true;
            try
            {
                var g = OpenSpaceStage(null, Pilot("arms"));
                g.hud.lessons.End();
                var home = g.worlds.Plan(g.smother.Holds.First(h => h.worship).key);
                g.ArriveAt(home.star);
                PutShip(g, home.at - home.at.normalized * (home.radius + 1500f), home.at, Vector3.up);
                g.skies.Truce();
                var v = Down(g, home);
                Visit.atOnce = false;
                for (int i = 0; i < 20; i++) g.Step(Beat);
                var s = v.explore.smother;
                g.sounds.heard = new List<string>();
                var mid = s.smombies.Aggregate(Vector3.zero, (a, b) => a + b.At) / s.smombies.Count;
                PutFeet(v, mid);
                Wait(v, 20f);
                int many = g.sounds.heard.Count(n => n.StartsWith("Smombie"));
                Say(s.smombies.Count >= 7 && many > s.smombies.Count * 3, $"{s.smombies.Count} smombies groan {many} times in 20 seconds, so {many * 2.3f / 20f:0.0} of them at once");
                Say(Enumerable.Range(1, 4).All(i => g.sounds.heard.Contains("Smombie" + i)) && !g.sounds.heard.Zip(g.sounds.heard.Skip(1), (a, b) => a == b && a.StartsWith("Smombie")).Any(o => o), "all four groans, never the same one twice in a row");
                g.sounds.heard.Clear();
                foreach (var b in s.smombies.Skip(2).ToList()) b.Fall();
                g.Step(Beat);
                Say(g.sounds.heard.Contains("SmombieDown"), "one that falls asleep is heard");
                g.sounds.heard.Clear();
                Wait(v, 1.2f);
                foreach (var b in s.smombies.Skip(2)) b.state = Beast.State.Gone;
                g.sounds.heard.Clear();
                Wait(v, 20f);
                int few = g.sounds.heard.Count(n => n.StartsWith("Smombie") && n != "SmombieDown");
                Say(few > 0 && few * 2 < many, $"two of them groan {few} times");
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Beasts.tame = false;
            Debug.Log("[Spork] groans check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// The giant in everything it does.
        public static void BossPictures()
        {
            Beasts.tame = true;
            var v = Taken(Try(1, 11, 6301), 5, true);
            var g = v.game;
            var x = v.explore;
            var s = x.smother;
            var b = (SmotherBoss)s.boss;
            g.hud.lessons.End();
            foreach (var r in s.roots) { r.guards = 0; r.Hit(99f, x.You, Weapon.Lance); }
            s.knot.guards = 0;
            b.still = true;
            var up = Vector3.up * 7f;
            Vector3 Mid() => s.knot.at + up;
            // (So far before it, on the side of the ship.)
            Vector3 Before(float far, float turn = 0f) { var at = s.knot.at + Quaternion.Euler(0f, turn, 0f) * -new Vector3(s.knot.at.x, 0f, s.knot.at.z).normalized * far; at.y = v.site.HeightAt(at.x, at.z); return at; }
            void See(Vector3 from, Vector3 to, string name, bool hud = false, float pitch = 0f)
            {
                PutFeet(v, from);
                var d = Quaternion.LookRotation(to - from).eulerAngles;
                (v.cam.yaw, v.cam.pitch, v.cam.distance) = (d.y + 6f, pitch, 4f);
                v.player.transform.rotation = Quaternion.Euler(0f, d.y, 0f);
                for (int i = 0; i < 3; i++) { v.cam.Snap(); g.Step(Beat); }
                Shot(g, name, hud);
            }
            void From(float far, string name, bool hud = false, float turn = 0f) => See(Before(far, turn), Mid(), name, hud, far < 20f ? -14f : -7f);
            From(26f, "boss-0-sleeps");
            PutFeet(v, Before(20f));
            Wait(v, 0.3f);
            b.Wake();
            float at = 0f;
            foreach (var (t, name) in Enumerable.Range(0, 24).Select(i => (0.6f + i * 1.06f, $"scene-{i:00}"))) { for (; at < t; at += Beat) g.Step(Beat); Shot(g, "boss-" + name, true); }
            From(24f, "boss-2-stands", true);
            From(17f, "boss-3-near", false, -25f);
            // (As one sees it while one plays: from where one stands.)
            void Act(char what, float secs, string name, int stage = 0, float turn = 0f)
            {
                b.round = stage;
                PutFeet(v, Before(14f, turn));
                v.player.health = 1f;
                Wait(v, 1f);
                b.Do(what, v.player.transform.position);
                for (float t = 0f; t < secs; t += Beat) { { var to = s.knot.at - v.player.transform.position; (v.cam.yaw, v.cam.pitch, v.cam.distance) = (Quaternion.LookRotation(new Vector3(to.x, 0f, to.z)).eulerAngles.y, -10f, 2.6f); } g.Step(Beat); }
                Shot(g, name, true);
                Wait(v, 6f);
            }
            Act('P', 1.2f, "boss-4-rears");
            Act('P', 1.9f, "boss-5-pounds", 1);
            Act('V', 1.1f, "boss-6-vines");
            Act('V', 1.1f, "boss-7-ring", 2);
            Act('L', 1.2f, "boss-8-aims", 1);
            Act('L', 2.4f, "boss-9-laser", 1);
            Act('X', 2.5f, "boss-10-crossed", 2);
            Act('S', 0.8f, "boss-a-winds");
            Act('S', 1.75f, "boss-b-sweeps");
            Act('B', 1.3f, "boss-c-seeds", 1);
            Act('B', 3.6f, "boss-d-flowers", 1);
            b.Tidy();
            Act('Q', 0.9f, "boss-e-loops", 1);
            Act('Q', 1.75f, "boss-f-blades", 1);
            Act('I', 2.3f, "boss-g-breathes", 2);
            Act('G', 1.7f, "boss-11-hovers", 2);
            Act('G', 3.4f, "boss-12-holds", 2);
            b.round = 0;
            PutFeet(v, Before(18f));
            foreach (var a in b.arms.Where(a => a.There).ToList()) a.Hit(99f, x.You, Weapon.Lance);
            Wait(v, 4f);
            See(Before(21f), s.knot.Middle, "boss-13-open", true);
            s.knot.Hit(999f, x.You, Weapon.Lance);
            Wait(v, 1f);
            From(24f, "boss-14-second", true);
            Wait(v, 4f);
            b.Die();
            Wait(v, 1.2f);
            foreach (var o in x.beasts.all.ToList()) o.Fall();
            From(23f, "boss-15-dies");
            Wait(v, 2.4f);
            From(23f, "boss-16-falls");
            Beasts.tame = false;
        }
    }
}

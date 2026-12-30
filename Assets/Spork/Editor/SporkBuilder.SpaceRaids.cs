using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Gameplay;
using Spork.ModernWarStage;
using Spork.SpaceStage;
using Spork.UI;
using Spork.WarStage;
using UnityEditor;
using UnityEngine;
using Raids = Spork.SpaceStage.Raids;

namespace Spork.EditorTools
{
    /// The space stage: the checks and pictures of raids on your towns.
    public static partial class SporkBuilder
    {
        /// The game stands at a star where nobody lives, over a world with a town of yours of so many houses.
        static PlanetPlan OwnTown(SpaceStageGame g, int houses, int guns = 0, int form = 2)
        {
            var p = Try((int)PlanetKind.Desert, form, 4100 + form);
            SetDown(g, p, false);
            g.space.changed.Add(new Change { key = p.Key, air = 1f, warmth = 1f, water = 1f, life = 1f, houses = houses, guns = guns, grows = Worlds.GrowsIn, landed = true, town = new Vector2(0f, -90f) });
            g.space.woken.Add(p.Key);
            g.worlds.Begin();
            var on = g.worlds.Plan(p.Key);
            var light = -on.at.normalized;
            PutShip(g, on.at + (light + Vector3.up * 0.5f).normalized * (on.radius + 900f), on.at, Vector3.up);
            return on;
        }
        static Change TownOf(SpaceStageGame g, PlanetPlan p) => g.space.changed.Find(c => c.key == p.Key);
        static People ThePirates(SpaceStageGame g) => g.peoples.all.First(p => p.temper == Temper.Pirates);
        /// The warning is over at once.
        static void Come(SpaceStageGame g) { g.space.raid.left = 0.01f; Wait(g, 0.1f); }
        /// To another star, where nobody bothers anybody.
        static void Elsewhere(SpaceStageGame g) => g.ArriveAt(g.stars.all.Where(s => s.id > 0 && s.people < 0 && s != g.system.star).OrderBy(s => (s.at - g.system.star.at).sqrMagnitude).First().id);

        /// Check: raids come as often as they may and with as many ships as they should; one is warned; the line at the top and the map show it; it is the same raid in space,
        /// on foot and from afar; the guns of the town shoot; however it ends little is lost; and it is saved.
        [MenuItem("Spork/Check Space Raids")]
        public static void CheckSpaceRaids()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] raids: " + (ok ? "ok    " : "WRONG ") + what); }
            Beasts.tame = true;
            try
            {
                // When, and how many.
                var g = OpenSpaceStage();
                g.hud.lessons.End();
                for (int i = 0; i < 40; i++) g.raids.Step(60f);
                Say(!g.raids.On, "without a town nobody comes");
                var p = OwnTown(g, 12, 0);
                float t = 0f;
                g.space.raidNext = Raids.First;
                while (!g.raids.On && t < 2000f) { g.raids.Step(1f); t += 1f; }
                Say(Mathf.Abs(t - Raids.First) < 3f && g.raids.Now.key == p.Key && g.raids.Now.ships == 1, $"the first comes {t / 60f:0.0} minutes after the first town, with one ship");
                Say(g.raids.Now.left >= Raids.WarnLeast - 1f && g.raids.Now.left <= Raids.WarnMost && g.hud.events.Last.Contains(g.raids.Name), "a warning: \"" + g.hud.events.Last + "\"");
                g.Step(0.02f);
                g.hud.Step(0.02f);
                Say(g.hud.goal.text.Contains(g.raids.Name) && g.hud.goalWay.text.Contains(":"), $"at the top: \"{g.hud.goal.text}\", \"{g.hud.goalWay.text}\"");
                int most = 0, least = 9;
                var c = TownOf(g, p);
                for (int bands = 0; bands < 14; bands++) foreach (int h in new[] { 5, 30 }) { g.space.bands = bands; c.houses = h; most = Mathf.Max(most, g.raids.Many(c)); least = Mathf.Min(least, g.raids.Many(c)); }
                (g.space.bands, c.houses) = (0, 12);
                Say(least == 1 && most == Skies.MostFoes, $"{least} to {most} ships, more with every band you beat");

                // From afar: the map, and how it goes on without you.
                Elsewhere(g);
                g.raids.Begin(c, ThePirates(g), 3);
                Say(g.raids.Now.left >= Raids.WarnLeast - 1f, $"from the next star one hears of it {g.raids.Now.left:0} s ahead");
                int by = g.system.star.id;
                var town_ = g.raids.Star;
                g.ArriveAt(g.stars.all.OrderByDescending(s => (s.at - town_.at).sqrMagnitude).First().id);
                g.raids.Begin(c, ThePirates(g), 3);
                Say(g.raids.Now.left == Raids.WarnMost, $"and from the far end {g.raids.Now.left:0} s");
                g.ArriveAt(by);
                g.map.Open();
                for (int i = 0; i < 5; i++) g.map.Step(0.03f);
                Say(g.map.Raided == g.raids.Star && g.map.chosen != null, "the map shows it, with " + g.map.chosen.name + " chosen");
                g.map.Close();
                g.Step(0.02f);
                g.hud.Step(0.02f);
                Say(g.hud.goalWay.text.Contains(":") && g.hud.goalWay.text.Length > 25, "and the line says how to get there: \"" + g.hud.goalWay.text + "\"");
                g.space.shells = 1000f;
                float Goes()
                {
                    g.space.raid.left = 0.01f;
                    float s = 0f;
                    while (g.raids.On && s < 400f) { g.raids.Step(0.1f); s += 0.1f; }
                    return s;
                }
                float took = Goes();
                float loss = 1000f - g.space.shells;
                Say(took > 60f && took < 140f && loss == 3 * Raids.PerShip + 12 * Raids.PerHouse && c.houses == 9, $"nobody helps: after {took:0} s they leave with {loss:0} shells, and {12 - c.houses} houses fall (\"{g.hud.events.Last}\")");
                Say(g.space.raidNext >= Raids.Quiet, $"the next one comes in {g.space.raidNext / 60f:0.0} minutes at the soonest");
                (c.houses, g.space.shells) = (5, 20f);
                g.raids.Begin(c, ThePirates(g), 6);
                Goes();
                Say(c.houses == Worlds.First && g.space.shells == 0f, "a small town keeps its first houses, and nobody owes them anything");
                (c.houses, c.guns, g.space.shells) = (30, 3, 1000f);
                g.raids.Begin(c, ThePirates(g), 3);
                took = Goes();
                Say(c.houses == 30 && g.space.shells == 1000f, $"with three guns the town drives three ships away by itself, in {took:0} s");
                var friend = g.peoples.all.Where(q => q.temper == Temper.Friendly).OrderBy(q => (g.peoples.Nearest(q, g.stars.all[p.Key / 8]).at - g.stars.all[p.Key / 8].at).magnitude).First();
                g.space.With(friend).met = true;
                g.space.With(friend).mood = 80f;
                bool near = g.skies.Friend(g.stars.all[p.Key / 8], ThePirates(g)) != null;
                (c.guns, c.houses) = (0, 12);
                g.raids.Begin(c, ThePirates(g), 1);
                Goes();
                Say(c.houses == (near ? 12 : 11), near ? "friends nearby help, too, without you" : "(no friend lives near enough to help)");
                g.space.With(friend).mood = 0f;

                // Guns: the town's own, and those you buy.
                (c.houses, c.guns, g.space.shells) = (9, 0, 1000f);
                int first = -1;
                for (float s = 0f; s < 1500f && c.houses < 30; s += 0.5f) { g.worlds.Step(0.5f); if (first < 0 && c.guns > 0) first = c.houses; }
                Say(first == 10 && c.guns == 3, $"the town buys its first gun with {first} houses, and has {c.guns} with {c.houses}");
                (c.houses, c.guns, g.space.shells) = (6, 0, 650f);
                Say(g.worlds.Arm(p) && g.worlds.Arm(p) && !g.worlds.Arm(p) && c.guns == 2 && g.space.shells == 150f, "one can buy them sooner, 200 and 300 shells, as long as one has them");
                c.houses = 12;
                for (float s = 0f; s < Worlds.GrowsIn + 1f; s += 0.5f) g.worlds.Step(0.5f);
                Say(c.guns == 2, "the town doesn't buy what it has");

                // Saved in the middle.
                g.raids.Begin(c, ThePirates(g), 4);
                (g.space.raid.left, g.space.raid.harm, g.space.raid.ships) = (0f, 0.4f, 2);
                var back = SpaceSave.Of(new SaveData { space = JsonUtility.FromJson<SpaceSave>(JsonUtility.ToJson(g.space)) });
                Say(back.raid.There && back.raid.key == p.Key && back.raid.ships == 2 && back.raid.harm == 0.4f && back.changed.Find(x => x.key == p.Key).guns == 2, "saved in the middle, it goes on where it was");
                back.changed.Clear();
                Say(!SpaceSave.Of(new SaveData { space = back }).raid.On, "a raid on a town that isn't there is forgotten");
                var old = SpaceSave.Of(new SaveData { space = new SpaceSave { version = 4, shells = 70f, changed = { new Change { key = p.Key, air = 1f, warmth = 1f, water = 1f, life = 1f, houses = 27, landed = true } } } });
                Say(old.version == SpaceSave.Version && !old.raid.On && old.raidNext == Raids.First && old.changed[0].guns == 3 && old.shells == 70f, "older games open: big towns have their guns, and nobody comes at once");

                // In space, and won.
                g = OpenSpaceStage();
                p = OwnTown(g, 14, 1);
                c = TownOf(g, p);
                g.space.shells = 500f;
                g.raids.Begin(c, ThePirates(g), 3);
                Come(g);
                Say(g.skies.fighting && g.skies.Foes == 3 && g.skies.raid == p, "there they are: three ships over the town");
                int bolts = 0;
                Wait(g, 14f, () => { bolts = Mathf.Max(bolts, g.skies.Bolts); return false; });
                Say(g.raids.Now.harm > 0.02f && bolts > 0, $"they shoot at it: {g.raids.Now.harm * 100f:0}% of its strength is gone after 14 s, up to {bolts} shots at once");
                g.hud.Step(0.02f);
                Say(g.hud.goalWay.text.Contains("%"), "\"" + g.hud.goalWay.text + "\"");
                // Away and back: as many as before.
                int left = g.skies.Foes;
                int at = g.system.star.id;
                Elsewhere(g);
                Wait(g, 1f);
                g.ArriveAt(at);
                p = g.raids.Town;
                Wait(g, 0.2f);
                Say(g.raids.On && g.skies.Foes == left && left == g.raids.Now.ships, $"whoever leaves and comes back finds the same {left} ships");
                var light = -p.at.normalized;
                PutShip(g, p.at + (light + Vector3.up * 0.4f).normalized * (p.radius + 1000f), p.at, Vector3.up);
                float secs = 0f;
                g.space.raid.harm = 0f;
                for (; secs < 240f && g.raids.On; secs += 0.025f) { g.flight.LetGo(); Chase(g); (g.shield, g.hull) = (1f, 1f); g.Step(0.025f); }
                Say(!g.raids.On && c.houses >= 14 && g.space.bands == 1 && g.space.shells > 700f, $"won after {secs:0} s: {g.space.shells - 500f:0} shells, a band beaten, no house lost (\"{g.hud.events.Last}\")");
                Say(!g.skies.fighting && g.skies.raid == null, "and all is quiet");

                // The guns alone, while you only look on.
                g = OpenSpaceStage();
                p = OwnTown(g, 30, 3);
                c = TownOf(g, p);
                g.raids.Begin(c, ThePirates(g), 1);
                Come(g);
                PutShip(g, p.at - p.at.normalized * -(p.radius + 4000f), p.at, Vector3.up);
                for (secs = 0f; secs < 200f && g.raids.On; secs += 0.025f) { g.flight.LetGo(); (g.shield, g.hull) = (1f, 1f); g.flight.at = p.at + Vector3.up * (p.radius + 3200f); g.Step(0.025f); }
                Say(!g.raids.On && c.houses == 30, $"you only look on: three guns bring one ship down in {secs:0} s");

                // Lost in space: you are towed, and they take what they came for.
                (c.guns, c.houses) = (0, 30);
                g.raids.Begin(c, ThePirates(g), 5);
                g.space.shells = 900f;
                Come(g);
                PutShip(g, g.skies.Spot + (g.skies.Spot - p.at).normalized * 500f, p.at, Vector3.up, 0f);
                (g.shield, g.hull) = (0f, 0.01f);
                for (secs = 0f; secs < 200f && g.skies.tow <= 0f && g.raids.On; secs += 0.025f) { g.flight.LetGo(); g.flight.throttle = 0f; g.shield = 0f; g.hull = Mathf.Min(g.hull, 0.01f); g.Step(0.025f); }
                Say(g.skies.tow > 0f, $"your ship is beaten after {secs:0} s, and you are towed");
                Wait(g, 12f);
                Say(!g.raids.On && c.houses < 30, $"they get away with it: {c.houses} houses are left");
                Say(g.skies.tow <= 0f && g.visit == null && !g.skies.fighting, "and the game goes on");

                // Paid.
                g = OpenSpaceStage();
                p = OwnTown(g, 12, 0);
                c = TownOf(g, p);
                g.raids.Begin(c, ThePirates(g), 2);
                g.space.shells = 900f;
                Come(g);
                g.talk.Open(g.raids.Who, false);
                g.Step(0.02f);
                Answer(g, "Pay");
                g.talk.Close();
                Wait(g, 1f);
                Say(!g.raids.On && c.houses == 12 && !g.skies.fighting && g.space.raidNext >= Raids.Quiet - 2f, $"paid, they go and leave the town alone ({g.space.shells:0} shells left)");

                // On foot.
                g = OpenSpaceStage(null, Pilot("arms"));
                p = OwnTown(g, 20, 2);
                c = TownOf(g, p);
                g.space.shells = 500f;
                var v = Down(g, p);
                Say(v.explore.town.guns.Count == 2, "two guns stand in the town");
                var town = v.explore.town;
                bool free = true;
                var way = (new Vector3(0f, 0f, 0f) - town.middle).normalized;
                foreach (var gun in town.guns) free &= Vector3.Cross(way, gun.foot.position - town.middle).magnitude > 4f;
                Say(free && GoTo(v, town.middle + way * 12f, 90f), "and one still walks into it between them");
                g.raids.Begin(c, ThePirates(g), 3);
                Come(g);
                Say(g.raids.OnFoot, "they come while you stand in it");
                Wait(v, 7f);
                Say(v.explore.raid != null && v.explore.raid.Alive + (3 - g.raids.Now.ships) == 3, $"{v.explore.raid?.Alive} ships circle over the houses");
                g.hud.Step(0.02f);
                Say(g.hud.goalWay.text.Contains("%") && v.explore.raid.Near != null, "\"" + g.hud.goalWay.text + "\"");
                float low = 99f, high = 0f;
                for (int i = 0; i < 200; i++) { g.Step(0.025f); foreach (var f in v.explore.raid.flyers) if (f.There) { float h = f.at.y - v.site.HeightAt(f.at.x, f.at.z); (low, high) = (Mathf.Min(low, h), Mathf.Max(high, h)); } }
                Say(low > 8f && high < 60f, $"between {low:0} and {high:0} m over the ground");
                g.space.raid.harm = 0f;
                v.explore.arms.Take(Weapon.Lance);
                for (secs = 0f; secs < 150f && g.raids.On; secs += Beat)
                {
                    var f = v.explore.raid.flyers.Where(x => x.There).OrderBy(x => (x.at - v.Eye).sqrMagnitude).FirstOrDefault();
                    if (f != null) LookAt(v, f.at);
                    v.explore.arms.held = f != null && !v.explore.arms.tooHot;
                    v.player.health = 1f;
                    g.Step(Beat);
                }
                v.explore.arms.held = false;
                Say(!g.raids.On && c.houses >= 20 && g.space.bands == 1 && g.space.shells > 700f, $"with the lance and two guns they are beaten in {secs:0} s, for {g.space.shells - 500f:0} shells");
                Wait(v, 14f);
                Say(v.explore.raid == null, "then nothing of them is left");
                // One that goes badly, seen from below.
                g.raids.Begin(c, ThePirates(g), 6);
                c.guns = 0;
                foreach (var gun in town.guns) Object.DestroyImmediate(gun.foot.gameObject);
                town.guns.Clear();
                Come(g);
                int had = c.houses;
                for (secs = 0f; secs < 200f && g.raids.On; secs += Beat) { v.player.health = 1f; g.Step(Beat); }
                Settle(g);
                Say(!g.raids.On && c.houses < had && g.visit != null && g.visit.plan.houses <= c.houses, $"nobody stops six of them: after {secs:0} s {had - c.houses} houses are gone, and you still stand there");
                g = OpenSpaceStage();
                Say(!g.raids.On && g.space.raidNext == Raids.First, "another game knows nothing of all this");
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            finally { Beasts.tame = false; Visit.atOnce = false; SaveGame.pathOverride = TestSavePath(true); }
            Debug.Log("[Spork] raids check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// The warning, the map, the ships over the town from space and from its streets, the guns, and the panel.
        public static void SpaceRaidPictures()
        {
            Beasts.tame = true;
            var g = OpenSpaceStage(null, Pilot("arms"));
            var p = OwnTown(g, 22, 3);
            var c = TownOf(g, p);
            string dir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(dir);
            g.space.bands = 4;
            Elsewhere(g);
            g.raids.Begin(c, ThePirates(g), 5);
            Wait(g, 0.5f);
            Shot(g, "raid-0-warning", true);
            g.map.Open();
            for (int i = 0; i < 20; i++) g.map.Step(0.03f);
            g.map.Choose(g.raids.Star);
            g.hud.canvas.enabled = false;
            UiKit.CaptureWith(g.map.canvas, g.cam);
            for (int i = 0; i < 2; i++) { Canvas.ForceUpdateCanvases(); g.map.Step(0f); Canvas.ForceUpdateCanvases(); Render(g.cam, Path.Combine(dir, "raid-1-map.png"), 1920, 1080); }
            g.map.Close();
            g.ArriveAt(p.Key / 8);
            p = g.raids.Town;
            Come(g);
            Wait(g, 8f);
            void Over(float far, float side) { var d = (g.skies.Spot - p.at).normalized; var s = Vector3.Cross(d, Vector3.up).normalized; PutShip(g, g.skies.Spot + d * far + s * side, g.skies.Spot + d * 60f, d); }
            Over(320f, 200f);
            for (int i = 0; i < 24; i++) { (g.shield, g.hull) = (1f, 1f); g.flight.throttle = 0f; Wait(g, 0.05f); }
            Shot(g, "raid-2-space", true);
            Over(200f, 420f);
            for (int i = 0; i < 16; i++) { (g.shield, g.hull) = (1f, 1f); g.flight.throttle = 0f; Wait(g, 0.05f); }
            Shot(g, "raid-3-space-near", true);

            g = OpenSpaceStage(null, Pilot("arms"));
            p = OwnTown(g, 22, 3);
            c = TownOf(g, p);
            var v = Down(g, p);
            var t = v.explore.town;
            var way = -new Vector3(t.middle.x, 0f, t.middle.z).normalized;
            void Stand(float off, float turn, float pitch, float far)
            {
                PutFeet(v, t.middle + Quaternion.Euler(0f, turn, 0f) * way * off);
                (v.cam.yaw, v.cam.pitch, v.cam.distance) = (Mathf.Atan2(-way.x, -way.z) * Mathf.Rad2Deg + turn, pitch, far);
                v.player.transform.rotation = Quaternion.Euler(0f, v.cam.yaw, 0f);
                v.cam.Snap();
            }
            Stand(52f, 0f, 8f, 5f);
            Wait(v, 1f);
            Shot(g, "raid-4-guns");
            v.game.wake.Open();
            g.Step(0.02f);
            UiKit.CaptureWith(v.game.wake.canvas, g.cam);
            Shot(g, "raid-5-panel", true);
            v.game.wake.Close();
            g.space.bands = 4;
            g.raids.Begin(c, ThePirates(g), 5);
            Come(g);
            Stand(56f, 0f, -4f, 5f);
            Wait(v, 7f);
            Shot(g, "raid-6-foot", true);
            Stand(20f, 25f, -8f, 4f);
            Wait(v, 1.5f);
            Shot(g, "raid-7-street", true);
            v.explore.arms.Take(Weapon.Lance);
            for (int i = 0; i < 30; i++)
            {
                var f = v.explore.raid.flyers.Where(x => x.There).OrderBy(x => (x.at - v.Eye).sqrMagnitude).First();
                LookAt(v, f.at);
                v.explore.arms.held = true;
                g.Step(Beat);
            }
            Shot(g, "raid-8-lance", true);
            v.explore.arms.held = false;
            var hit = v.explore.raid.flyers.First(x => x.There);
            hit.Hit(50f, v.Eye, Weapon.Lance);
            for (int i = 0; i < 26; i++) { LookAt(v, hit.at); g.Step(Beat); }
            Shot(g, "raid-9-falls");
            Beasts.tame = false;
            Visit.atOnce = false;
            Debug.Log("[Spork] raid pictures done");
        }
    }
}

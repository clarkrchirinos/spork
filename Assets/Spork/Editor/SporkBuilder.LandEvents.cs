using System.IO;
using System.Linq;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.UI;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The creature stage's goals, meteor showers and fires (see LandGoals and LandEvents): the check on them, and pictures.
    public static partial class SporkBuilder
    {
        [MenuItem("Spork/Render Land Events")]
        public static void RenderLandEvents()
        {
            ShaderUtil.allowAsyncCompilation = false;
            string shots = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "previews");
            Directory.CreateDirectory(shots);
            var game = OpenCreatureStage();
            var p = game.player;
            var cam = game.cam.Cam;
            const float dt = 1f / 30f;
            void Run(float seconds) { for (float t = 0f; t < seconds; t += dt) { p.Heal(1f); game.Step(dt); } }
            void Shot(string name) => Render(cam, Path.Combine(shots, "117-" + name + ".png"));
            void Stand(float x, float z, float yaw)
            {
                p.transform.SetPositionAndRotation(new Vector3(x, Island.Height(x, z), z), Quaternion.Euler(0f, yaw, 0f));
                p.velocity = Vector3.zero;
                game.cam.yaw = yaw;
                game.cam.Snap();
            }
            UiKit.CaptureWith(game.hud.Canvas, cam);
            Run(2f);
            Shot("goal");
            Stand(10f, -70f, 20f);
            game.events.Begin(LandEvents.Kind.Stars);
            Run(3.2f);
            Shot("shooting stars");
            for (int i = 0; i < 6; i++) { Run(i == 0 ? 6f : 2.3f); Shot("rocks " + i); }
            for (int i = 0; i < 400 && game.events.stars.Falling; i++) Run(0.1f);
            Run(1f);
            var shard = game.events.stars.ShardSpots.OrderBy(s => (s - p.transform.position).magnitude).First();
            Stand(shard.x - 1f, shard.z - 5f, 12f);
            Run(0.5f);
            Shot("shard");
            game.events.Stop();
            game.events.stars.Clear();
            for (int turn = 0; turn < 12 && !game.events.Begin(LandEvents.Kind.Fire); turn++) Stand(p.transform.position.x + 8f, p.transform.position.z + 8f, turn * 40f);
            var fire = game.events.fire;
            void Near(float off, float yaw) { var d = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward; var at = fire.Start - d * off; Stand(at.x, at.z, yaw); }
            Run(9f);
            Shot("smoke");
            for (int i = 0; i < 3; i++) { Near(15f, i * 120f); Run(0.6f); Shot("fire " + i); }
            Near(9f, 60f); Run(5f); Shot("fire near");
            game.day.time = DayCycle.MidnightAt;
            Near(15f, 200f); Run(1.5f); Shot("fire at night");
            game.day.time = 0.1f;
            for (int i = 0; i < 1200 && game.events.Now == LandEvents.Kind.Fire; i++) Run(0.1f);
            Near(13f, 60f); Run(2f); Shot("burnt");
            Debug.Log("[Spork] land event pictures saved");
        }

        /// Check: there is always one clear goal, with where it is, and it goes on when it is done; meteor showers and fires come
        /// now and then, are told in time, can be got out of, never beat the creature, and leave nothing behind.
        [MenuItem("Spork/Check Land Events")]
        public static void CheckLandEvents()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            foreach (var name in new[] { "LandMark", "LandEmber", "Fire", "LandFire" })
            {
                var m = Sea.Look(name);
                Expect($"the {name} look is there and its shader works", m != null && m.shader != null && m.shader.isSupported && !ShaderUtil.ShaderHasError(m.shader));
            }
            const float dt = 1f / 30f;
            var game = OpenCreatureStage();
            var p = game.player;
            var goals = game.goals;
            var events = game.events;
            void Run(float seconds) { for (float t = 0f; t < seconds; t += dt) game.Step(dt); }
            void Stand(Vector3 at) { p.transform.position = new Vector3(at.x, Island.Height(at.x, at.z), at.z); p.velocity = Vector3.zero; p.vy = 0f; p.grounded = true; }

            // ---- The goals, one after the other.
            Expect("which way it is, in words", LandGoals.Tell(Vector3.zero, new Vector3(0f, 0f, 42f), Vector3.forward) == "40 m, straight ahead" && LandGoals.Tell(Vector3.zero, new Vector3(-12f, 0f, 0f), Vector3.forward) == "12 m, to your left"
                && LandGoals.Tell(Vector3.zero, new Vector3(12f, 0f, 0f), Vector3.forward) == "12 m, to your right" && LandGoals.Tell(Vector3.zero, new Vector3(0f, 0f, -12f), Vector3.forward) == "12 m, behind you" && LandGoals.Tell(Vector3.zero, Vector3.right, Vector3.forward) == "right here");
            Run(1f);
            Expect("the first goal is to eat", goals.At == LandGoals.Goal.Eat && game.hud.goalText.text.Contains("0 of 3") && goals.Way.Contains(" m, ") && goals.marker.gameObject.activeSelf);
            Expect("what it points at can be eaten", goals.Where.HasValue && (game.food.bushes.Exists(b => (b.at - goals.Where.Value).magnitude < 0.1f) || game.food.trees.Exists(t => (t.o.at - new Vector2(goals.Where.Value.x, goals.Where.Value.z)).magnitude < 0.1f)));
            for (int i = 0; i < 2; i++) goals.Ate();
            Run(0.5f);
            Expect("it counts", game.hud.goalText.text.Contains("2 of 3"));
            goals.Ate();
            int dna = game.dna;
            Run(0.2f);
            Expect("done: it says so, and gives a little DNA once", game.hud.wayText.text.StartsWith("Done!") && game.dna == dna + LandGoals.Prize);
            Run(LandGoals.Cheer + 0.4f);
            Expect("then comes the next: a place, by name", game.dna == dna + LandGoals.Prize && goals.At == LandGoals.Goal.Explore && game.island.places.Exists(o => goals.Text == "Find " + o.name && !game.found.Contains(o.name) && (o.at - goals.Where.Value).magnitude < 0.1f));
            // (Each one is made to be done, the way playing would do it.)
            var wild = game.wild;
            var nest = wild.nests.Find(n => n.entry.kind != Spork.Creature.CreatureKind.Fierce);
            var seen = new System.Collections.Generic.List<LandGoals.Goal>();
            bool texts = true, places = true;
            for (int i = 0; i < 12 && goals.At != LandGoals.Goal.Grow; i++)
            {
                var at = goals.At;
                seen.Add(at);
                texts &= goals.Text.Length > 8 && goals.Text.Length < 52;
                places &= goals.Where.HasValue;
                switch (at)
                {
                    case LandGoals.Goal.Explore: game.found.Add(game.island.places.First(o => !game.found.Contains(o.name)).name); break;
                    case LandGoals.Goal.Meet: nest.met = true; break;
                    case LandGoals.Goal.Win: game.Befriend(nest.members[0]); break;
                    case LandGoals.Goal.Dig: game.bones.MarkDug(game.bones.piles[0]); break;
                    case LandGoals.Goal.Change: goals.Changed(); break;
                    case LandGoals.Goal.Pack: wild.Invite(nest.members[0]); break;
                    case LandGoals.Goal.Nest: foreach (var w in nest.members) if (!w.friend) game.Befriend(w); break;
                    case LandGoals.Goal.Places: foreach (var o in game.island.places) game.found.Add(o.name); break;
                    case LandGoals.Goal.Giant: wild.giants[0].beatenOnce = true; break;
                }
                p.Heal(1f);
                Run(0.2f + LandGoals.Cheer + 0.4f);
                if (goals.At == at) { Debug.Log("[Spork] stuck at " + at); break; }
            }
            Debug.Log("[Spork] goals: " + string.Join(", ", seen));
            Expect("one leads to the next, to the last", goals.At == LandGoals.Goal.Grow && seen.Count == 9);
            Expect("each says in a few words what to do, and where", texts && places);
            Expect("the last one is the brain", goals.Text.StartsWith("Fill your brain") && goals.Where.HasValue);
            Expect("there is no arrow on the screen", game.hud.Canvas.GetComponentsInChildren<Transform>(true).All(t => t.name != "Pointer"));

            // Saving keeps the goal; a save from before there were goals starts at one that isn't done yet.
            string was = Spork.Gameplay.SaveGame.pathOverride;
            Spork.Gameplay.SaveGame.pathOverride = Path.Combine(Application.temporaryCachePath, "goal-check.json");
            try
            {
                goals.Begin((int)LandGoals.Goal.Eat, 0);
                game.xp = 20;
                goals.Begin((int)LandGoals.Goal.Eat, 2);
                game.Save();
                var s = Spork.Gameplay.SaveGame.Read();
                Expect("the goal is saved", s.landGoal == (int)LandGoals.Goal.Eat && s.landCount == 2);
                s.landGoal = s.landCount = 0;
                s.xp = 180;
                int before = s.dna;
                game.LoadSave(s);
                Run(0.5f);
                Expect("an old save goes on from the first thing not done yet, without paying for the rest", goals.At == LandGoals.Goal.Change && game.dna == before);
            }
            finally
            {
                File.Delete(Spork.Gameplay.SaveGame.FilePath);
                Spork.Gameplay.SaveGame.pathOverride = was;
            }

            // ---- When things happen.
            game = OpenCreatureStage();
            (p, events, goals, wild) = (game.player, game.events, game.goals, game.wild);
            var stars = events.stars;
            var fire = events.fire;
            for (float t = 0f; t < 400f; t += 1f) events.Step(1f);
            Expect("nothing happens by itself in the checks", events.count == 0);
            events.on = true;
            float first = 0f;
            Stand(new Vector3(10f, 0f, -70f));
            while (events.Now == LandEvents.Kind.None && first < 400f) { events.Step(0.1f); first += 0.1f; }
            Expect($"in the game the first comes after {first:0} s", first >= LandEvents.FirstLeast - 1f && first <= LandEvents.FirstMost + 30f);
            events.Stop();
            float gap = 0f;
            game.fighting = wild.all[0];
            while (events.Now == LandEvents.Kind.None && gap < 400f) { events.Step(0.1f); gap += 0.1f; }
            Expect("it waits while you fight", gap >= 399f);
            game.fighting = null;
            events.Step(0.1f);
            for (int i = 0; i < 40 && events.Now == LandEvents.Kind.None; i++) events.Step(0.5f);
            Expect("and comes when that is over", events.Now != LandEvents.Kind.None && events.count == 2);
            events.Stop();
            events.on = false;

            // ---- The meteor shower, standing still in the open.
            var spot = new Vector3(10f, 0f, -70f);
            Stand(spot);
            int kids = events.transform.childCount;
            events.Begin(LandEvents.Kind.Stars);
            Expect("it is told in time", game.hud.LastToast.Contains("glowing circles") && events.Danger && game.hud.events.Showing > 0);
            float firstMark = -1f, lowest = 1f, least = 99f;
            bool good = true;
            var marks = new System.Collections.Generic.Dictionary<Vector3, float>();
            var ran = 0;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            double worst = 0;
            int steps = 0;
            for (float t = 0f; t < 60f && stars.Falling; t += dt)
            {
                foreach (var m in stars.Marks) if (!marks.ContainsKey(m)) { marks[m] = t; if (firstMark < 0f) firstMark = t; }
                int landed = stars.Landed;
                double at0 = watch.Elapsed.TotalMilliseconds;
                events.Step(dt);
                worst += watch.Elapsed.TotalMilliseconds - at0;
                steps++;
                if (stars.Landed > landed)
                {
                    var gone = marks.Keys.First(m => !stars.Marks.Contains(m) && marks[m] >= 0f);
                    least = Mathf.Min(least, t - marks[gone]);
                    marks[gone] = -1f;
                    ran = Mathf.Max(ran, wild.all.Count(w => w.fear.HasValue));
                }
                game.look.Step(dt, p.transform.position, 1f);
                p.Step(dt);
                lowest = Mathf.Min(lowest, p.health);
            }
            foreach (var m in marks.Keys)
                good &= Island.Depth(m.x, m.z) <= 0f && (new Vector2(m.x, m.z) - Island.NestSpot).magnitude >= LandEvents.FromHome && wild.nests.All(n => new Vector2(n.at.x - m.x, n.at.z - m.z).magnitude >= LandEvents.FromNests);
            Debug.Log($"[Spork] meteor shower: {stars.Landed} rocks, first circle after {firstMark:0.0} s, {least:0.00} s to get away, {stars.hits} hits standing still, health at least {lowest:0.00}, {stars.ShardsLeft} shards, {worst / steps:0.000} ms a step");
            Expect("rocks fall, first only shooting stars", stars.Landed >= 14 && firstMark >= StarFall.Before - 0.1f);
            Expect("each is announced well before it lands", least > 2.4f);
            Expect("never on a nest or in the water", good);
            Expect("standing still you get hit, but never beaten", stars.hits >= 2 && lowest >= LandEvents.LeastHealth - 0.01f && lowest < 1f && game.deaths == 0);
            Expect("the ground is burnt where they fell", game.look.burns.Count >= 14);
            Expect("it takes hardly any time", worst / steps < 0.6);
            int shards = stars.ShardsLeft;
            Expect("some bring a star shard, and the goal says to pick them up", shards >= 3 && shards <= StarFall.Shards && events.Goal.Contains("star shards") && events.Where.HasValue && !events.Danger);
            dna = game.dna;
            for (int i = 0; i < shards && stars.ShardsLeft > 0; i++) { Stand(stars.ShardSpots.First()); for (int k = 0; k < 25; k++) events.Step(dt); }
            Expect("walking into them picks them up", stars.found == shards && game.dna == dna + shards * StarFall.ShardDna);
            events.Step(dt);
            Expect("then it is over", events.Now == LandEvents.Kind.None && events.Goal == null);
            for (int i = 0; i < 1100; i++) events.Step(0.1f);
            Expect("and after a while the rocks are gone", events.transform.childCount == kids);

            // Somebody who walks out of the circles isn't hit.
            Stand(spot);
            p.Heal(1f);
            events.Begin(LandEvents.Kind.Stars);
            for (float t = 0f; t < 60f && stars.Falling; t += dt)
            {
                p.walkTo = null;
                foreach (var m in stars.Marks)
                {
                    var off = p.transform.position - m; off.y = 0f;
                    if (off.magnitude < StarFall.Circle + 0.6f) p.walkTo = p.transform.position + (off.magnitude > 0.05f ? off.normalized : Vector3.right) * 5f;
                }
                events.Step(dt);
                p.Step(dt);
                game.look.Step(dt, p.transform.position, 1f);
            }
            Debug.Log($"[Spork] walking out of the circles: {stars.hits} hits of {stars.Landed}");
            Expect("walking out of the circles is enough", stars.hits <= 1);
            events.Stop();
            Expect("it can stop at once", events.Now == LandEvents.Kind.None && events.transform.childCount == kids);

            // Creatures run from it.
            var shy = wild.nests[0].members[0];
            int scared = wild.Scare(shy.Position + Vector3.right * 2f, 10f);
            float fromIt = 0f;
            var bang = shy.Position + Vector3.right * 2f;
            Stand(shy.Position + Vector3.forward * 30f);
            game.cam.Snap();
            for (int i = 0; i < 90; i++) wild.Step(dt, p, game.cam.Cam);
            fromIt = (shy.Position - bang).magnitude;
            Expect($"creatures run from it ({scared} ran, one is {fromIt:0} m away)", scared > 0 && fromIt > 6f && ran >= 0);
            for (int i = 0; i < 300; i++) wild.Step(dt, p, game.cam.Cam);
            Expect("and calm down again", !shy.fear.HasValue && shy.state == WildCreature.State.Wander);

            // ---- The fire.
            Stand(spot);
            p.Heal(1f);
            bool began = events.Begin(LandEvents.Kind.Fire);
            float away = (fire.Start - p.transform.position).magnitude;
            Expect($"a fire breaks out {away:0} m away", began && away >= Wildfire.Least - 3f && away <= Wildfire.Far + 6f && game.hud.LastToast.Contains("Smoke!") && events.Goal.Contains("flames"));
            int most = 0;
            float lasted = 0f;
            bool dry = true;
            for (; lasted < 200f && events.Now == LandEvents.Kind.Fire; lasted += 0.1f)
            {
                events.Step(0.1f);
                game.look.Step(0.1f, p.transform.position, 1f);
                most = Mathf.Max(most, fire.flames.Count);
                foreach (var f in fire.flames) dry &= Island.Depth(f.at.x, f.at.z) <= 0f && (new Vector2(f.at.x, f.at.z) - Island.NestSpot).magnitude >= LandEvents.FromHome && wild.nests.All(n => (n.at - f.at).magnitude >= LandEvents.FromNests - 1f);
            }
            Debug.Log($"[Spork] fire: {fire.lit} flames in all, {most} at once, burnt out after {lasted:0} s");
            Expect("it spreads, but only so far, and never to a nest", most >= 5 && most <= Wildfire.Most && fire.lit <= Wildfire.All && dry);
            Expect("left alone it burns itself out", lasted > 25f && lasted < 100f && game.hud.LastToast.Contains("burnt itself out"));
            Expect("it leaves black ground", game.look.BurntAt(fire.Start + new Vector3(0.9f, 0f, 0.3f)) > 0.95f);
            for (int i = 0; i < 160; i++) game.look.Step(1f, p.transform.position, 1f);
            Expect("where the grass grows again in time", game.look.burns.Count == 0);

            Stand(spot);
            began = events.Begin(LandEvents.Kind.Fire);
            for (int i = 0; i < 80; i++) events.Step(0.1f);
            Stand(fire.flames[0].at);
            lowest = 1f;
            for (int i = 0; i < 200 && fire.flames.Count > 0; i++) { events.Step(0.1f); lowest = Mathf.Min(lowest, p.health); }
            Expect("standing in the flames hurts, but never beats you", lowest < 0.95f && lowest >= LandEvents.LeastHealth - 0.01f);
            events.Stop();
            Stand(spot);
            began = events.Begin(LandEvents.Kind.Fire);
            for (int i = 0; i < 80; i++) events.Step(0.1f);
            dna = game.dna;
            p.health = 1f;
            int jumps0 = 0;
            for (int i = 0; i < 60 && events.Now == LandEvents.Kind.Fire && fire.Nearest(out var flame); i++, jumps0++)
            {
                // A jump that ends on it.
                p.grounded = false;
                events.Step(dt);
                Stand(flame);
                for (int k = 0; k < 12 && events.Now == LandEvents.Kind.Fire; k++) events.Step(dt);
            }
            Debug.Log($"[Spork] fire put out in {jumps0} jumps, {fire.stamped} flames stamped out, health {p.health:0.00}");
            Expect("jumping on the flames puts it out, and is worth DNA", events.Now == LandEvents.Kind.None && fire.stamped >= 4 && game.dna == dna + fire.stamped * Wildfire.StampDna + Wildfire.OutDna && game.hud.LastToast.Contains("put the fire out"));

            // The editor, being beaten and the ending clear it all away.
            events.Begin(LandEvents.Kind.Stars);
            for (int i = 0; i < 100; i++) events.Step(0.1f);
            game.Die();
            Expect("being beaten ends it", events.Now == LandEvents.Kind.None && events.transform.childCount == kids);
            events.Begin(LandEvents.Kind.Stars);
            for (int i = 0; i < 100; i++) events.Step(0.1f);
            game.OpenEditor();
            Expect("so does the creator, and nothing of it is seen there", events.Now == LandEvents.Kind.None && events.transform.childCount == kids && !goals.marker.gameObject.activeSelf);
            game.editor.Close();
            foreach (char c in CreatureStageGame.StarsCode) game.TypeForCheck(c);
            bool typed = events.Now == LandEvents.Kind.Stars;
            foreach (char c in CreatureStageGame.BurnCode) game.TypeForCheck(c);
            Expect("the test codes start them", typed && events.Now == LandEvents.Kind.Fire);
            events.Stop();
            Debug.Log("[Spork] land events check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using Spork.SpaceStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The two guards of the heart: the one with many heads and the spider (plans/mini-bosses.md).
    public static partial class SporkBuilder
    {
        static Visit Guarded(int kind) => Taken(Try(kind == Smother.ManyHeads ? 1 : 2, 5, 6301), 5, false, null, kind);
        static readonly Vector3 Level = new Vector3(1f, 0f, 1f);

        /// A pretend player fights one of them: burns what it is told to burn, and gets out of the way of what it is shown. So many seconds.
        static float DuelGuard(Visit v, float most, System.Action look = null)
        {
            var g = v.game;
            var x = v.explore;
            var s = x.smother;
            var b = (MiniBoss)s.boss;
            float t = 0f;
            Vector3 Off() => Vector3.Scale(v.player.transform.position - (b.Bare ? s.knot.Middle : b.Spot), Level);
            if (Off().magnitude > 24f) GoTo(v, s.knot.at, 90f, () => x.faint > 0f || Off().magnitude < 20f, 0.9f);
            if (!x.arms.drawn) x.arms.Take(Weapon.Lance);
            bool cool = false;
            var all = new List<ITarget>();
            float Order(ITarget o, Vector3 at)
            {
                float d = (o.Middle - at).magnitude;
                if (o is Spider.Young) return d < 6f ? d - 60f : d + 90f;
                if (o is Spider.Eyes) return -30f;
                if (o is ManyHeads.Head h) return d + (h.does == ManyHeads.Does.Stump ? -50f : h.does == ManyHeads.Does.Sticks ? -20f : 0f) + 6f * h.health;
                if (o is Spider.Leg l) return d + (l.does == Spider.Does.Sticks ? -10f : 0f) + 3f * l.health;
                return d;
            }
            for (; t < most && !s.done && x.faint <= 0f; t += Beat)
            {
                var at = v.player.transform.position;
                all.Clear();
                b.Reach_(all);
                var prey = b.Bare ? s.knot : all.Where(o => o.There).OrderBy(o => Order(o, at)).FirstOrDefault();
                if (prey != null) LookAt(v, prey.Middle);
                cool = x.arms.heat > 0.93f || cool && x.arms.heat > 0.3f;
                x.arms.held = prey != null && !cool;
                var flee = b.Danger(at, out bool jump);
                if (jump && v.player.grounded) v.player.jumpPressed = true;
                var light = v.player.health < 0.7f ? b.gifts.OrderBy(o => (o.at - at).sqrMagnitude).FirstOrDefault() : null;
                if (flee is Vector3 f) Aside(v, f, 1f);
                else if (light != null && v.player.grounded) Aside(v, light.at - at, 0.9f);
                else if (v.player.grounded && Off().magnitude > 14f) Aside(v, -Off(), 0.8f);
                else if (v.player.grounded && Off().magnitude < 9f && (!b.Bare || b is ManyHeads)) Aside(v, Off(), 0.8f);
                g.Step(Beat);
                look?.Invoke();
            }
            x.arms.held = false;
            return t;
        }

        [MenuItem("Spork/Check Heads")]
        public static void CheckHeads() => CheckGuard(Smother.ManyHeads, "heads", Smother.HeadsName, new[] { ('B', "a bite"), ('T', "bites in a row"), ('S', "burning sap"), ('F', "hot breath"), ('D', "the mound"), ('R', "the scream"), ('G', "the great bite") }, HeadsOwn);
        [MenuItem("Spork/Check Spider")]
        public static void CheckSpider() => CheckGuard(Smother.Spider, "spider", Smother.SpiderName, new[] { ('S', "a stab"), ('D', "three stabs"), ('W', "webs"), ('J', "a leap"), ('C', "a charge"), ('E', "small spiders") }, SpiderOwn);

        /// Check: its opening scene; every attack hurts whoever stands still and nobody who gets out of the way; its own rule; two stages; sinking down keeps its strength; and a whole
        /// fight takes about three minutes.
        static void CheckGuard(int kind, string word, string title, (char, string)[] attacks, System.Action<Visit, System.Action<bool, string>> own)
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log($"[Spork] {word}: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                Beasts.tame = true;
                var v = Guarded(kind);
                var g = v.game;
                var x = v.explore;
                var s = x.smother;
                var b = (MiniBoss)s.boss;
                g.hud.lessons.End();
                g.sounds.heard = new List<string>();
                Vector3 At(Vector3 mid, float far) { var o = Vector3.Scale(v.site.rampFoot - s.knot.at, Level); if (Vector3.Scale(mid - s.knot.at, Level).magnitude > 8f) o = Vector3.Scale(s.knot.at - mid, Level); return mid + o.normalized * far; }
                Say(v.plan.lair == (kind == Smother.ManyHeads ? Lair.Wastes : Lair.Woods), $"it has a world of its own: {v.plan.About}");
                Say(s.guard == kind && !s.heart && s.roots.Count == 0 && s.wardens.Count == 0, $"{g.hud.goal.text}: {g.hud.goalWay.text}");
                PutFeet(v, At(s.knot.at, 22f));
                Wait(v, 0.4f);
                Say(b.state == Giant.State.Sleeps, "asleep as long as everything is calm. " + g.hud.goalWay.text);
                b.still = true;
                Beasts.tame = false;
                PutFeet(v, At(s.knot.at, 58f));
                float light = g.system.sunlight.intensity;
                Wait(v, 7f);
                Say(b.state == Giant.State.Sleeps && b.dread > 0.2f && v.sky.dread > 0.2f && g.system.sunlight.intensity < light && b.thumped > 1 && b.Hush == 0 && v.player.health > 0.99f, $"on your way to it the day goes dark ({b.dread:0%}), and the ground thumps ({b.thumped} times)");
                PutFeet(v, At(s.knot.at, MiniBoss.Wakes + 5f));
                Wait(v, 3f);
                Say(b.state == Giant.State.Sleeps && b.dread > 0.6f && b.Hush == 1 && g.sounds.Of("Smother", true).want == 0f, $"near it is darker still ({b.dread:0%}), and the music stops");
                PutFeet(v, At(s.knot.at, 22f));
                Wait(v, 0.2f);
                Say(b.state == Giant.State.Rises && b.Scene && !x.CanAct, "you come near: you can only watch");
                var stood = v.player.transform.position;
                bool early = false, inside = false, silent = false, card = false;
                for (float t = 0.2f; t < b.NameAt - 0.2f; t += Beat)
                {
                    v.player.move = Vector2.up;
                    g.Step(Beat);
                    early |= g.hud.giant_.alpha > 0f;
                    silent |= b.Hush == 2 && g.sounds.all.All(o => o.want == 0f);
                    card |= g.hud.card_.alpha > 0.99f && g.hud.cardName.text == title.ToUpperInvariant() && g.hud.cardUnder.text != "";
                    var c = g.cam.transform.position;
                    inside |= c.y < v.site.land.Height(c.x, c.z) + 0.3f;
                }
                Say(b.Tall > 7.5f && !inside && g.sounds.heard.Contains("Burst") && g.sounds.heard.Contains("Warden"), $"there it is, {b.Tall:0.0} m high; the view is never in the ground");
                Say(silent && card, "silence before it comes, and then its name, big: " + g.hud.cardUnder.text);
                Wait(v, 1.6f);
                Say(!early && g.hud.card_.alpha <= 0f && g.hud.giant_.alpha > 0.9f && g.hud.giantName.text == title && g.hud.events.Seen < 0.01f, $"then its bar appears: {g.hud.giantName.text}, {g.hud.giantStage.text}");
                Say((v.player.transform.position - stood).magnitude < 0.5f && v.player.health > 0.99f, "nothing happened to you meanwhile");
                Wait(v, 2.4f);
                Say(!b.Scene && x.CanAct && v.cam.follow && g.hud.events.Seen > 0.99f && b.dread < 0.5f && Mathf.Abs(g.cam.fieldOfView - 60f) < 16f && b.state == Giant.State.Fights, $"then the view is behind you again, and it begins: {g.hud.goalWay.text}");
                Wait(v, 1.5f);
                Say(b.Seen, "all of it is to be seen");
                float whole = s.knot.health;
                s.knot.Hit(9f, x.You, Weapon.Lance);
                if (b is ManyHeads) Say(!s.knot.Shut && s.knot.health == whole - 9f && b.Left == 4, $"its main head can be burnt from the beginning, while {b.Left} others hunt");
                else Say(s.knot.Shut && s.knot.health == whole, "its heart can't be burnt yet");
                Say(g.sounds.Of("Fight", true).want > 0f, "the music of a fight");

                foreach (var (what, name) in attacks)
                    foreach (bool flees in new[] { false, true })
                    {
                        float least = 1f;
                        int jumps = v.player.jumps;
                        b.hurts.Clear();
                        for (int k = 0; k < 4; k++)
                        {
                            Wait(v, 4f);
                            b.Tidy();
                            PutFeet(v, At(b.Spot, 11f));
                            Wait(v, 1.2f);
                            v.player.health = 1f;
                            b.Do(what, v.player.transform.position);
                            for (float t = 0f; t < 5.8f; t += Beat)
                            {
                                if (flees)
                                {
                                    var f = b.Danger(v.player.transform.position, out bool jump);
                                    if (jump && v.player.grounded) v.player.jumpPressed = true;
                                    if (f.HasValue) Aside(v, f.Value, 0.95f);
                                }
                                g.Step(Beat);
                                least = Mathf.Min(least, v.player.health);
                            }
                        }
                        Say(flees ? least > 0.99f : least < 0.96f && least > 0.4f, $"{name}: {(flees ? "who gets out of the way" : "who stands still")} keeps {least:0%}{(v.player.jumps > jumps ? $", with {v.player.jumps - jumps} jumps" : "")}{(b.hurts.Count > 0 ? " (" + string.Join(", ", b.hurts.Keys) + ")" : "")}");
                    }
                v.player.health = 1f;
                b.Tidy();
                PutFeet(v, At(b.Spot, 11f));
                Wait(v, 4f);
                own(v, Say);
                v.player.health = 1f;

                // The first stage by hand.
                void Beat_() { var all = new List<ITarget>(); for (int i = 0; i < 40 && b.Left > 0; i++) { all.Clear(); b.Reach_(all); foreach (var o in all) if (o.There && !(o is Spider.Eyes)) o.Hit(99f, x.You, Weapon.Lance); g.Step(Beat); } }
                if (b is ManyHeads)
                {
                    // However many of the others one burns, it goes on; only the main head counts.
                    Beat_();
                    Wait(v, 1f);
                    Say(b.Left == 0 && b.state == Giant.State.Fights && !s.done, "all the others are burnt, and still it fights. " + g.hud.goalWay.text);
                    Wait(v, ManyHeads.GrowsBack + 1.5f);
                    Say(b.Left == ManyHeads.Slots, $"and soon there are {b.Left} of them again");
                }
                else
                {
                    Beat_();
                    Say(b.Left == 0 && b.state == Giant.State.Sinks, "enough of it is burnt. " + g.hud.goalWay.text);
                    Wait(v, 3f);
                    float high = s.knot.Middle.y - v.site.HeightAt(s.knot.Middle.x, s.knot.Middle.z);
                    Say(b.Bare && !s.knot.Shut && high < 5f, $"its heart lies open, {high:0.0} m over the ground");
                }
                s.knot.Hit(999f, x.You, Weapon.Lance);
                Say(b.round == 1 && Mathf.Abs(b.Health - 0.5f) < 0.01f && !s.done, $"however hard one hits, a stage takes half ({b.Health:0%} left)");
                Wait(v, 5f);
                Say(b.Left == 6 && b.state == Giant.State.Fights, $"second stage: {b.Left} to burn. {g.hud.giantStage.text.Replace("\n", ", ")}");
                if (!(b is ManyHeads))
                {
                    Beat_();
                    Wait(v, MiniBoss.StaysOpen + 5f);
                    Say(b.round == 1 && b.Left == 2 && b.state == Giant.State.Fights, $"left alone it shuts again, with {b.Left} to burn");
                }
                float was = b.Health;
                // (Or one of its green lights helps you up again.)
                b.gifts.Clear();
                v.player.health = 0f;
                Wait(v, 3f);
                Say(x.faint <= 0f && b.Health == was && b.Left == 6 && b.round == 1 && (v.player.transform.position - v.site.rampFoot).magnitude < 6f, $"you sink down and wake in your ship: it has {b.Health:0%}, and {b.Left} to burn");
                b.still = false;

                // And now a whole fight.
                v = Guarded(kind);
                (g, x, s, b) = (v.game, v.explore, v.explore.smother, (MiniBoss)v.explore.smother.boss);
                g.hud.lessons.End();
                int sank = 0, odd = 0;
                float took = 0f, low = 1f;
                string wrong = "";
                var rounds = new HashSet<int>();
                var legs = new List<Vector3[]>();
                for (int i = 0; i < 6 && !s.done; i++)
                {
                    took += DuelGuard(v, 400f, () =>
                    {
                        rounds.Add(b.round);
                        low = Mathf.Min(low, v.player.health);
                        legs.Clear();
                        if (b is ManyHeads m) legs.AddRange(m.heads.Where(h => h.Lives && h.does != ManyHeads.Does.Digs && h.does != ManyHeads.Does.Dives && h.does != ManyHeads.Does.Grows && h.does != ManyHeads.Does.Bursts).Select(h => h.at));
                        if (b is Spider p) legs.AddRange(p.legs.Where(l => l.Lives).Select(l => l.at));
                        foreach (var l in legs) if (!b.Scene && l.Any(p => float.IsNaN(p.x + p.y + p.z) || p.y < v.site.land.Height(p.x, p.z) - 1.8f || (p - s.knot.at).magnitude > 45f)) { odd++; wrong = $"{l.Min(p => p.y - v.site.land.Height(p.x, p.z)):0.0} m, {l.Max(p => (p - s.knot.at).magnitude):0} m away, {b.state} {(b as Spider)?.mode}"; }
                    });
                    if (s.done) break;
                    sank++;
                    Wait(v, 3f);
                }
                Say(s.done && rounds.Count == 2, $"a pretend player beats it in {took:0} seconds, in {rounds.Count} stages, sinks down {sank} times (health at least {low:0%})");
                Debug.Log($"[Spork] {word}: NOTE what hurt it: " + string.Join(", ", b.hurts.Select(h => $"{h.Key} {h.Value:0.00}")));
                Say(took > 150f && took < 215f, $"it takes about three minutes ({took:0} seconds)");
                Say(odd == 0, $"nothing of it goes through the ground nor too far ({odd}{(odd > 0 ? ": " + wrong : "")})");
                Say(b.state == Giant.State.Dies && g.smother.Guarding.All(o => o.kind != kind) && !g.smother.Beaten, "it is beaten, and the heart has one guard less");
                Wait(v, 14f);
                Say(Settle(g) && g.visit?.explore.smother == null, "then nothing of it is left: " + g.hud.goal.text);

                // And on other worlds, hilly or smooth.
                foreach (var (sort, land, seed) in new[] { (0, 2, 6310), (3, 8, 6322), (1, 11, 6334) })
                {
                    v = Taken(Try(sort, land, seed), 5, false, null, kind);
                    (s, b) = (v.explore.smother, (MiniBoss)v.explore.smother.boss);
                    v.game.hud.lessons.End();
                    float t = 0f;
                    int fell = 0;
                    for (int i = 0; i < 4 && !s.done && t < 400f; i++) { t += DuelGuard(v, 400f); if (!s.done) { fell++; Wait(v, 3f); } }
                    Say(s.done && t > 140f && t < 220f, $"on {v.plan.name} ({v.plan.About}, {seed}): {t:0} seconds, sinks down {fell} times{(s.done ? "" : $", stuck: {b.state}, {b.Left} left, {b.Spot - s.knot.at}, you {v.player.transform.position - s.knot.at}")}");
                }

                // The word to try it out.
                g = OpenSpaceStage(null, Pilot("arms"));
                var hold = g.smother.TryGuard(kind);
                Say(hold != null && g.smother.GuardOf(hold.key) == kind && g.worlds.Plan(hold.key).guard == kind && g.smother.Guarding.Count(o => o.kind == kind) == 1, $"the word \"{(kind == Smother.ManyHeads ? SpaceStageGame.HeadsCode : SpaceStageGame.SpiderCode)}\" brings it to the nearest world");
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Beasts.tame = false;
            Debug.Log($"[Spork] {word} check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Burn a head, and two grow back; never more than six. And after its great bite the main head burns twice as well.
        static void HeadsOwn(Visit v, System.Action<bool, string> say)
        {
            var b = (ManyHeads)v.explore.smother.boss;
            var knot = v.explore.smother.knot;
            var you = v.explore.You;
            for (int i = 0; i < 2; i++)
            {
                var h = b.heads.First(o => o.There);
                int was = b.Left;
                b.gifts.Clear();
                h.Hit(99f, you, Weapon.Lance);
                Wait(v, 0.5f);
                bool stump = h.does == ManyHeads.Does.Stump && !h.There && b.Left == was - 1 && b.gifts.Count == 1;
                Wait(v, ManyHeads.GrowsBack + 1.5f);
                say(stump && b.Left == Mathf.Min(ManyHeads.Slots, was + 1), $"a burnt head leaves a green light and a stump, and two grow back: {was} before, now {b.Left}");
            }
            b.Do('G', v.player.transform.position);
            float least = 9f;
            for (float t = 0f; t < 2.6f; t += Beat) { v.player.health = 1f; v.game.Step(Beat); least = Mathf.Min(least, knot.Middle.y - v.site.HeightAt(knot.Middle.x, knot.Middle.z)); }
            float before = knot.health;
            knot.Hit(1f, you, Weapon.Lance);
            say(b.main == ManyHeads.Main.Lies && Mathf.Abs(before - knot.health - 2f) < 0.01f && least < 4f, $"after its great bite the main head lies there, {least:0.0} m over the ground, and burns twice as well. " + v.game.hud.goalWay.text);
            Wait(v, ManyHeads.MainLies);
        }

        /// Webs make you slow; its eyes make it stumble; its little ones fall at once.
        static void SpiderOwn(Visit v, System.Action<bool, string> say)
        {
            var b = (Spider)v.explore.smother.boss;
            var you = v.explore.You;
            float Goes(float secs) { var was = v.player.transform.position; for (float t = 0f; t < secs; t += Beat) { Aside(v, Vector3.Cross(Vector3.up, v.player.transform.position - b.Spot), 0.6f); v.game.Step(Beat); } return (v.player.transform.position - was).magnitude; }
            float free = Goes(0.5f);
            b.Do('W', v.player.transform.position);
            for (float t = 0f; t < 3f && !b.Caught; t += Beat) v.game.Step(Beat);
            bool caught = b.Caught;
            float slow = Goes(0.5f);
            say(caught && slow < free * 0.6f, $"in a web you get {slow:0.0} m far instead of {free:0.0}");
            b.Tidy();
            Wait(v, 1f);
            b.Do('C', v.player.transform.position);
            Wait(v, 0.6f);
            bool rears = b.mode == Spider.Mode.Rears && b.eyes.There;
            string way = v.game.hud.goalWay.text;
            b.eyes.Hit(99f, you, Weapon.Lance);
            v.player.health = 1f;
            Wait(v, 1.5f);
            say(rears && b.mode == Spider.Mode.Stumbles && v.player.health > 0.99f, "shot in its eyes it stumbles, and can't charge. " + way);
            Wait(v, Spider.StumblesFor);
            b.Do('E', v.player.transform.position);
            Wait(v, 1.75f);
            int many = b.young.Count(y => y.There);
            float up = b.young.Where(y => y.There).Select(y => y.up).DefaultIfEmpty(0f).Max();
            Wait(v, 1.4f);
            bool stand = b.young.Count(y => y.There && y.up < 0.2f) == many;
            foreach (var y in b.young) if (y.There) y.Hit(Spider.YoungTough, you, Weapon.Lance);
            say(many == 3 && up > 1f && stand && !b.young.Any(y => y.There), $"{many} small spiders come down on threads (seen {up:0.0} m up), and one short burst is enough for each");
            Wait(v, 1f);
        }

        /// The worlds of the three giants: where you come down, and halfway there.
        public static void LairPictures()
        {
            Beasts.tame = true;
            foreach (int kind in new[] { 1, 2, 0 })
            {
                var v = kind > 0 ? Guarded(kind) : Taken(Try(1, 5, 6301), 5, true);
                var g = v.game;
                g.hud.lessons.End();
                var nest = v.explore.smother.knot.at;
                string word = new[] { "plains", "wastes", "woods" }[kind];
                void Stand(Vector3 at, float turn, float pitch, float far, string name)
                {
                    var to = nest - at;
                    float yaw = Quaternion.LookRotation(new Vector3(to.x, 0f, to.z)).eulerAngles.y + turn;
                    PutWalker(g, at.x, at.z, yaw, pitch, far);
                    Shot(g, $"lair-{word}-{name}");
                }
                var foot = v.site.rampFoot;
                Stand(foot, 0f, 4f, 4f, "1-ramp");
                Stand(foot, 130f, 4f, 4f, "2-round");
                Stand(Vector3.Lerp(foot, nest, 0.35f), 0f, -6f, 4f, "3-way");
                Stand(Vector3.Lerp(foot, nest, 0.35f), 90f, -8f, 4f, "4-side");
                Stand(nest + (foot - nest).normalized * 32f, 0f, -10f, 4f, "5-near");
                if (v.explore.smother.trees.Count > 0) { var t = v.explore.smother.trees[0]; var o = (foot - t).normalized * (kind == 2 ? 36f : 15f); nest = t; Stand(t + o, 0f, kind == 2 ? -22f : -8f, 4f, "6-tree"); }
                Debug.Log($"[Spork] lair {word}: {v.site.land.share:P0} to walk on, {v.explore.smother.trees.Count} trees, nest {(v.explore.smother.knot.at - foot).magnitude:0} m away");
            }
            Beasts.tame = false;
        }

        public static void HeadsPictures() => GuardPictures(Smother.ManyHeads, "heads", Scene_(24, 0.86f),
            new[] { ('B', 0.95f, 0), ('B', 1.7f, 0), ('S', 2.1f, 1), ('F', 2.2f, 0), ('D', 2.4f, 0), ('D', 5.1f, 0), ('R', 2.2f, 1), ('G', 1.2f, 0), ('G', 2.6f, 0) });
        public static void SpiderPictures() => GuardPictures(Smother.Spider, "spider", Scene_(24, 0.82f),
            new[] { ('S', 0.8f, 0), ('S', 1.4f, 0), ('W', 2.6f, 1), ('J', 2.2f, 0), ('J', 3.0f, 0), ('C', 1.3f, 0), ('E', 1.75f, 1), ('E', 3.1f, 1) });
        /// So many pictures of an opening scene, so far apart (seconds).
        static (float, string)[] Scene_(int many, float apart) => Enumerable.Range(0, many).Select(i => (0.4f + i * apart, "at")).ToArray();
        /// One of them in everything it does.
        static void GuardPictures(int kind, string word, (float, string)[] scene, (char, float, int)[] acts)
        {
            Beasts.tame = true;
            var v = Guarded(kind);
            var g = v.game;
            var x = v.explore;
            var s = x.smother;
            var b = (MiniBoss)s.boss;
            g.hud.lessons.End();
            b.still = true;
            Vector3 Before(float far, float turn = 0f) { var at = b.Spot + Quaternion.Euler(0f, turn, 0f) * Vector3.Scale(v.site.rampFoot - s.knot.at, Level).normalized * far; at.y = v.site.HeightAt(at.x, at.z); return at; }
            void Face(float pitch, float far) { var to = b.Spot - v.player.transform.position; (v.cam.yaw, v.cam.pitch, v.cam.distance) = (Quaternion.LookRotation(new Vector3(to.x, 0f, to.z)).eulerAngles.y + 5f, pitch, far); v.player.transform.rotation = Quaternion.Euler(0f, v.cam.yaw, 0f); }
            void From(float far, string name, bool hud, float turn = 0f, float pitch = -7f) { PutFeet(v, Before(far, turn)); for (int i = 0; i < 3; i++) { Face(pitch, 4f); v.cam.Snap(); g.Step(Beat); } Shot(g, word + "-" + name, hud); }
            From(24f, "0-sleeps", true);
            PutFeet(v, Before(20f));
            Wait(v, 0.3f);
            b.Wake();
            float at_ = 0f;
            int n = 1;
            foreach (var (t, name) in scene) { for (; at_ < t; at_ += Beat) g.Step(Beat); Shot(g, $"{word}-scene-{n++:00}-{name}", true); }
            Beasts.tame = false;
            From(20f, "2-stands", true);
            From(13f, "3-near", false, -25f, -12f);
            if (kind == Smother.Spider) { From(9f, "3-under", false, 0f, -30f); From(12f, "3-behind", false, 160f, -12f); }
            n = 0;
            foreach (var (what, secs, stage) in acts)
            {
                b.round = stage;
                b.Tidy();
                PutFeet(v, Before(12f));
                v.player.health = 1f;
                Wait(v, 1f);
                b.Do(what, v.player.transform.position);
                for (float t = 0f; t < secs; t += Beat) { Face(-8f, 3.2f); g.Step(Beat); }
                Shot(g, $"{word}-4-{(char)('a' + n++)}-{what}", true);
                Wait(v, 5.5f);
            }
            b.Tidy();
            b.round = 0;
            var all = new List<ITarget>();
            PutFeet(v, Before(14f));
            b.Reach_(all);
            all.First(o => o.There).Hit(99f, x.You, Weapon.Lance);
            Wait(v, 1f);
            From(12f, "5-burnt", true);
            for (int i = 0; i < 40 && b.Left > 0; i++) { all.Clear(); b.Reach_(all); foreach (var o in all) if (o.There) o.Hit(99f, x.You, Weapon.Lance); g.Step(Beat); }
            Wait(v, 3.5f);
            From(13f, "6-open", true, 0f, -4f);
            s.knot.Hit(999f, x.You, Weapon.Lance);
            Wait(v, 5f);
            From(18f, "7-second", true);
            b.Die();
            Wait(v, 1.6f);
            From(16f, "8-dies", false, -35f);
            Wait(v, 2f);
            From(16f, "9-falls", false, -35f);
            Beasts.tame = false;
        }
    }
}

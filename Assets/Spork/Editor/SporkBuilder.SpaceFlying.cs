using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Creature;
using Spork.Gameplay;
using Spork.Menu;
using Spork.ModernWarStage;
using Spork.SpaceStage;
using Spork.TribeStage;
using Spork.UI;
using Spork.WarStage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The space stage: building its scene, and the checks and pictures of flying.
    public static partial class SporkBuilder
    {
        const string SpaceScenePath = Root + "/Scenes/SpaceStage.unity";

        /// The materials only this stage has, in Resources/Look.
        static void BuildSpaceLook()
        {
            foreach (var (name, shader) in new[] { ("Globe", "Globe"), ("GlobeAir", "GlobeAir"), ("GlobeRing", "GlobeRing"), ("SpaceDust", "SpaceDust"), ("SiteGround", "SiteGround"), ("SiteSky", "SiteSky"), ("SiteClouds", "SiteClouds"), ("SiteGlass", "SiteGlass"), ("SiteWater", "LandWater"), ("SpaceLeap", "SpaceLeap"), ("MapSky", "MapSky"), ("MapStars", "MapStars"), ("MapGlobe", "MapGlobe"), ("SpaceGlow", "SpaceGlow"), ("MapStrand", "MapStrand") })
            {
                string path = Root + "/Resources/Look/" + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(SeaShader(shader)); AssetDatabase.CreateAsset(m, path); }
                m.shader = SeaShader(shader);
                // (The sheet reaches far out: its haze is worked out for each spot.)
                if (name == "SiteWater") m.SetFloat("_TrueFog", 1f);
                EditorUtility.SetDirty(m);
            }
        }

        /// Makes the space stage's scene: a camera, the sun's light, and the stage itself (which builds everything else when it starts).
        [MenuItem("Spork/Build Space Stage")]
        public static void BuildSpaceStage()
        {
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + n + ".mat");
            ReleaseUiInput();
            BuildSpaceLook();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 52f;
            cam.nearClipPlane = 0.4f;
            cam.farClipPlane = 60000f;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 2.1f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.85f;
            var game = new GameObject("Space stage").AddComponent<SpaceStageGame>();
            game.partMaterial = M("CellPart");
            game.glowMaterial = M("Glow");
            game.skinMaterial = M("CreatureSkin");
            EditorSceneManager.SaveScene(scene, SpaceScenePath);
            UseBuildOrder();
            AssetDatabase.SaveAssets();
            Debug.Log("[Spork] Built " + SpaceScenePath);
        }

        /// Opens the space stage on its own, with this ship (or the plain one) and creature.
        static SpaceStageGame OpenSpaceStage(Design ship = null, CreatureDesign who = null)
        {
            SaveGame.pathOverride = TestSavePath(true);
            var d = WarStageGame.OnItsOwn(1);
            if (who != null) d.creature = who;
            if (ship != null) d.modern = new ModernSave { version = 1, ships = { ship } };
            StageHandoff.StoreSpace(d, true);
            return StartStage<SpaceStageGame>(SpaceScenePath);
        }

        static void Fly(SpaceStageGame g, float secs, System.Action<ShipFlight> hands = null, float dt = 0.02f)
        {
            for (float t = 0f; t < secs; t += dt) { g.flight.LetGo(); hands?.Invoke(g.flight); g.Step(dt); }
            g.flight.LetGo();
        }

        /// Puts the ship somewhere at once: so far over a planet's ground, on that side of it, looking that way.
        static void PutShip(SpaceStageGame g, Vector3 at, Vector3 to, Vector3 up, float throttle = 0.4f)
        {
            var f = g.flight;
            (f.at, f.turn, f.turning, f.bank, f.boosting, f.throttle, f.speed) = (at, Quaternion.LookRotation(to - at, up), Vector3.zero, 0f, 0f, throttle, throttle * ShipFlight.Cruise);
            g.view.Snap();
            g.Step(0.0001f);
        }

        // ---------- Flying ----------

        /// Check: each key does what it says; it levels out by itself; nobody gets into a planet or the sun, from any side and at any speed; nobody
        /// is lost at the end of the system; the golden line and the lessons can be done, and the arrow points the right way.
        [MenuItem("Spork/Check Flight")]
        public static void CheckFlight()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] flight: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var g = OpenSpaceStage();
                var f = g.flight;
                Say(g.trial && !g.pause.saveButton.interactable, "opened to look at, nothing can be saved");
                float over = (f.at - g.Home.at).magnitude - g.Home.radius;
                var eye = g.cam.WorldToViewportPoint(g.system.bodies[0].at - f.at);
                Say(over > 60f && over < 300f, $"it begins over your own world ({over:0} m)");
                Say(eye.z > 0f && eye.x > 0f && eye.x < 1f && eye.y > 0f && eye.y < 1f, $"with the sun in view ({eye.x:0.00}, {eye.y:0.00})");
                Say(g.hud.lessons.On && g.hud.lessons.At == SpaceLessons.Lesson.Steer && g.hud.Target == null, "and the first lesson: steer");

                // Every key, out where nothing is.
                var free = new Vector3(3000f, 2600f, 9000f);
                void Free() => PutShip(g, free, free + Vector3.forward * 100f, Vector3.up);
                Free();
                float speed = f.speed;
                Fly(g, 2f, h => h.gas = 1f);
                Say(f.throttle > 0.95f && f.speed > speed * 1.6f, $"W: faster ({speed:0} to {f.speed:0})");
                Fly(g, 3f, h => h.gas = -1f);
                Fly(g, 2f);
                Say(f.speed < 4f, $"S: slower, until it stands ({f.speed:0.0})");
                Free();
                Fly(g, 1f, h => h.steer = Vector2.right);
                Say(f.Forward.x > 0.4f && Mathf.Abs(f.Forward.y) < 0.05f && f.bank < -8f, "D: to the right, leaning into it");
                Free();
                Fly(g, 1f, h => h.steer = Vector2.left);
                Say(f.Forward.x < -0.4f && f.bank > 8f, "A: to the left");
                Free();
                Fly(g, 1f, h => h.steer = Vector2.up);
                Say(f.Forward.y > 0.35f, "up: its nose goes up");
                Free();
                for (int i = 0; i < 12; i++) { g.Mouse_(new Vector2(0f, 14f)); Fly(g, 0.02f); }
                Fly(g, 0.8f);
                float nose = f.Forward.y;
                Fly(g, 1f);
                Say(nose > 0.12f && Mathf.Abs(f.Forward.y - nose) < 0.05f, $"the mouse forward: its nose goes up, and stays there ({nose:0.00})");
                Free();
                Fly(g, 1f, h => h.roll = 1f);
                float roll = Vector3.SignedAngle(Vector3.up, f.Up, f.Forward);
                Say(roll < -40f, $"E: it rolls to the right ({roll:0} degrees)");
                Fly(g, 5f);
                Say(Vector3.Angle(f.Up, Vector3.up) < 3f, $"let go: it levels out ({Vector3.Angle(f.Up, Vector3.up):0.0} degrees off)");
                f.turn = Quaternion.Euler(-20f, 40f, 179f);
                Fly(g, 8f);
                Say(Vector3.Angle(Vector3.ProjectOnPlane(Vector3.up, f.Forward), f.Up) < 3f, "also from upside down");
                Free();
                Fly(g, 3f, h => h.boost = true);
                Say(f.speed > ShipFlight.Cruise * 3f, $"Shift: it races ({f.speed:0})");
                float wide = g.cam.fieldOfView;
                Fly(g, 4f);
                Say(f.speed < ShipFlight.Cruise && g.cam.fieldOfView < wide - 5f, "and slows down again by itself");

                // A slow computer flies just as far.
                Free();
                Fly(g, 2f, h => h.steer = Vector2.right * 0.5f, 0.1f);
                var slow = f.at;
                Free();
                Fly(g, 2f, h => h.steer = Vector2.right * 0.5f, 0.005f);
                Say((slow - f.at).magnitude < 12f, $"the same way with 10 and with 200 pictures a second ({(slow - f.at).magnitude:0.0} m apart)");

                // Into everything, from everywhere.
                var dice = new System.Random(3);
                float D() => (float)dice.NextDouble() * 2f - 1f;
                foreach (var b in g.system.bodies)
                {
                    float least = float.MaxValue, stuck = float.MaxValue, eyes = float.MaxValue;
                    for (int k = 0; k < 14; k++)
                    {
                        Vector3 way;
                        do way = new Vector3(D(), D(), D()); while (way.sqrMagnitude < 0.1f || way.sqrMagnitude > 1f);
                        way.Normalize();
                        // (Straight at the middle, or a little beside it; at a walk or racing; some holding their course against it.)
                        var from = b.at + way * (b.radius * (k % 2 == 0 ? 1.6f : 3.2f) + 500f);
                        var aim = b.at + (k % 3 == 0 ? Vector3.zero : new Vector3(D(), D(), D()) * b.radius * 0.5f);
                        PutShip(g, from, aim, Mathf.Abs(way.y) > 0.9f ? Vector3.right : Vector3.up, 1f);
                        for (int i = 0; i < 500; i++)
                        {
                            f.LetGo();
                            f.boost = k % 2 == 0;
                            if (k % 4 == 3) { var to = Quaternion.Inverse(f.turn) * (b.at - f.at).normalized; f.steer = new Vector2(to.x, to.y) * 2f; }
                            g.Step(0.04f);
                            float gap = (f.at - b.at).magnitude - b.radius;
                            least = Mathf.Min(least, gap - b.gap);
                            eyes = Mathf.Min(eyes, (f.at + g.cam.transform.position - b.at).magnitude - b.radius);
                        }
                        var was = f.at;
                        Fly(g, 1f);
                        stuck = Mathf.Min(stuck, (f.at - was).magnitude);
                    }
                    Say(least > -0.5f && eyes > 1f && stuck > 60f, $"{(b.plan == null ? "the sun" : b.plan.name)}: nobody gets in (at least {least + b.gap:0} m over the ground, the camera {eyes:0}), nobody is stuck (at least {stuck:0} m a second later)");
                }

                // Away from everything.
                PutShip(g, Vector3.one.normalized * g.system.star.reach * 0.97f, Vector3.one * 99999f, Vector3.up, 1f);
                float most = 0f;
                bool said = false;
                for (int i = 0; i < 1500; i++) { f.LetGo(); f.boost = true; g.Step(0.04f); most = Mathf.Max(most, f.at.magnitude); said |= f.atTheEnd; }
                Say(said && most < g.system.star.reach * 1.25f, $"nobody gets lost out there (at most {most:0} of {g.system.star.reach:0})");

                // Doing only what the lessons and the golden line say.
                g = OpenSpaceStage();
                f = g.flight;
                var l = g.hud.lessons;
                void Until(System.Func<bool> done, float secs, System.Action<ShipFlight> hands) { for (float t = 0f; t < secs && !done(); t += 0.02f) { f.LetGo(); hands?.Invoke(f); g.Step(0.02f); } }
                Fly(g, 6f);
                Say(l.At == SpaceLessons.Lesson.Steer, "a lesson waits until it is done");
                Until(() => l.At == SpaceLessons.Lesson.Speed, 8f, h => h.steer = Vector2.right);
                Say(l.At == SpaceLessons.Lesson.Speed, "steer, then: " + l.Words);
                Until(() => l.At == SpaceLessons.Lesson.Look, 8f, h => h.boost = true);
                Say(l.At == SpaceLessons.Lesson.Look, "speed, then: " + l.Words);
                g.view.looking = true;
                Until(() => l.At == SpaceLessons.Lesson.Zoom, 8f, h => g.view.Look(new Vector2(1.2f, 0f)));
                g.view.looking = false;
                Say(l.At == SpaceLessons.Lesson.Zoom, "look, then: " + l.Words);
                int notches = 0;
                Until(() => l.At == SpaceLessons.Lesson.Out, 12f, h => { if (notches < 14 && !g.view.wantInside) { g.view.Zoom(1f); notches++; } });
                Say(l.At == SpaceLessons.Lesson.Out && notches < 14, $"zoom in ({notches} clicks of the wheel), then: " + l.Words);
                Until(() => !l.On, 12f, h => { if (g.view.wantInside) g.view.Zoom(-1f); });
                Say(!l.On && g.hud.Target == g.Moon && g.hud.goal.text != "" && g.hud.arrow.gameObject.activeSelf, "and out: the golden line says " + g.hud.goal.text);
                float left = 0f;
                bool Pilot(PlanetPlan to, float secs)
                {
                    float t = 0f;
                    for (; t < secs && !g.space.seen.Contains(to.Key); t += 0.02f)
                    {
                        f.LetGo();
                        // (Only what is on the screen: turn to where the arrow points.)
                        var way = Quaternion.Inverse(f.turn) * (to.at - f.at).normalized;
                        f.steer = way.z < 0f ? Vector2.right : new Vector2(way.x, way.y) * 3f;
                        f.boost = way.z > 0.9f;
                        g.Step(0.02f);
                    }
                    left = t;
                    return g.space.seen.Contains(to.Key);
                }
                // On foot: out of the ship, a few steps, and back.
                Visit.atOnce = true;
                bool Walk(PlanetPlan on, System.Action<Visit> down = null)
                {
                    for (float t = 0f; t < 20f && g.Landable != on; t += 0.02f)
                    {
                        f.LetGo();
                        var way = Quaternion.Inverse(f.turn) * (on.at - f.at).normalized;
                        f.steer = way.z < 0f ? Vector2.right : new Vector2(way.x, way.y) * 3f;
                        g.Step(0.02f);
                    }
                    f.LetGo();
                    Say(g.Landable == on && g.hud.press.text.Contains("land on"), "so near it says: " + g.hud.press.text);
                    if (!g.Land()) return false;
                    var v = g.visit;
                    for (float t = 0f; t < 12f && !v.CanBoard; t += 0.02f) g.Step(0.02f);
                    down?.Invoke(v);
                    Say(v.CanBoard && g.hud.goal.text != "" && g.hud.Target == null, "down there: " + g.hud.goal.text + ". " + g.hud.goalWay.text + " " + g.hud.events.Last);
                    v.usePressed = true;
                    for (float t = 0f; t < 12f && g.visit != null; t += 0.02f) g.Step(0.02f);
                    return g.visit == null;
                }
                Say(Pilot(g.Moon, 60f) && g.hud.At == SpaceHud.Goal.Moon, $"to your own moon: {left:0} seconds");
                Beasts.tame = true;
                Say(Walk(g.Moon, v =>
                {
                    Say(g.hud.At == SpaceHud.Goal.Walk, "first: " + g.hud.goal.text + ". " + g.hud.goalWay.text);
                    Say(GoTo(v, v.explore.treasures[0].at, 60f, () => g.hud.At == SpaceHud.Goal.Scan), "a few steps, and then: " + g.hud.goal.text);
                    int walks = 0;
                    for (; walks < 9 && g.hud.At == SpaceHud.Goal.Scan; walks++)
                    {
                        v.explore.scanPressed = true;
                        for (float t = 0f; t < 2f; t += 0.02f) g.Step(0.02f);
                        // (To what it shows, or a little on.)
                        var to = v.explore.treasures.Count > 0 ? v.explore.treasures[0].at : v.site.growths.plants[walks * 5 % v.site.growths.plants.Count].at;
                        if (g.hud.At == SpaceHud.Goal.Scan) GoTo(v, to, 60f);
                    }
                    Say(g.hud.At == SpaceHud.Goal.Another && g.space.finds.Count >= SpaceHud.FindsWanted, $"after {walks} times F and walking on: " + string.Join(", ", g.space.finds.Select(f => Finds.Name(g.Moon, f % 16))));
                    PutFeet(v, v.site.rampFoot + Vector3.back * 3f);
                    for (float t = 0f; t < 3f; t += 0.02f) g.Step(0.02f);
                }) && g.hud.At == SpaceHud.Goal.Another, "on it, and back again");
                var arrow = g.hud.arrow;
                while (g.hud.Target == null) g.Step(0.05f);
                Say(g.hud.Target != g.Moon && g.hud.Target != g.Home, "then: " + g.hud.goal.text + ", " + g.hud.Target.name);
                { var to = g.hud.Target; Say(Pilot(to, 120f) && Walk(to, v =>
                {
                    for (float t = 0f; t < 3f; t += 0.02f) g.Step(0.02f);
                    Say(g.hud.At == SpaceHud.Goal.Dare && arrow.gameObject.activeSelf && v.explore.light != null, "there: " + g.hud.goal.text + ". " + g.hud.goalWay.text);
                    GoTo(v, v.explore.light.Value, 60f, () => v.explore.dare != null);
                    string what = v.explore.dare != null ? v.explore.dare.Goal : "nothing";
                    Say(Play(v) && g.hud.At == SpaceHud.Goal.Leap, $"\"{what}\", and it is won: " + g.hud.events.Last);
                    PutFeet(v, v.site.rampFoot + Vector3.back * 3f);
                    for (float t = 0f; t < 3f; t += 0.02f) g.Step(0.02f);
                }) && g.hud.At == SpaceHud.Goal.Leap, $"on {to.name} ({to.About}), too, and then: " + g.hud.goal.text); }
                Visit.atOnce = false;
                Beasts.tame = false;
                foreach (var to in g.system.star.planets) if (!to.home && !g.space.seen.Contains(to.Key)) Say(Pilot(to, 120f), $"to {to.name} ({to.About}): {left:0} seconds, " + g.hud.events.Last);
                Fly(g, 3f);
                Say(g.hud.At == SpaceHud.Goal.Leap && g.hud.Target == null && !arrow.gameObject.activeSelf, "all seen, and no arrow before a star is chosen: " + g.hud.goal.text + ", " + g.hud.goalWay.text);
                // To other stars, each chosen on the map; Shift does the rest.
                void Leap(Star far)
                {
                    for (int hops = 0; hops < 12 && g.system.star != far; hops++)
                    {
                        g.map.Open();
                        var next = g.map.InReach(far) ? far : g.stars.NextOn(g.system.star, far, g.space.Reach);
                        g.map.Choose(next);
                        g.map.go.onClick.Invoke();
                        Fly(g, 0.1f);
                        var to = g.Course;
                        Say(!g.Busy && to == next && arrow.gameObject.activeSelf && g.hud.goalWay.text != "", $"a course is set: the arrow shows it, and \"{g.hud.goalWay.text}\"");
                        int known = g.space.stars.Count + (g.space.stars.Contains(next.id) ? 0 : 1);
                        float t = 0f;
                        for (; t < 20f && (g.system.star != next || g.leap.On); t += 0.02f) { f.LetGo(); f.boost = true; g.Step(0.02f); }
                        f.LetGo();
                        Say(g.system.star == next && g.space.stars.Count == known, $"at {next.name} after {t:0.0} seconds: " + g.hud.events.Last);
                        if (g.system.star != next) return;
                    }
                }
                void Talk(string with) { Answer(g, with); Fly(g, 0.1f); }
                // The first leap, to those who live nearest.
                var friend = g.peoples.all.Where(q => q.temper == Temper.Friendly).OrderBy(q => (g.peoples.Nearest(q, g.system.star).at - g.system.star.at).magnitude).First();
                var theirs = g.peoples.Nearest(friend, g.system.star);
                Leap(theirs);
                Fly(g, 3f);
                Say(g.hud.At == SpaceHud.Goal.Meet && g.hud.Target?.people == friend.number, $"then: {g.hud.goal.text}. {g.hud.goalWay.text}");
                Wait(g, 60f, () => g.Speaker != null && g.Speaker.who == friend);
                if (g.Speaker is OtherShip near) g.talk.Open(near.who, false);
                Fly(g, 0.1f);
                Say(g.talk.On && g.talk.who == friend, $"E, and they talk: \"{g.talk.words}\"");
                Talk("Greet them");
                Say(g.hud.At == SpaceHud.Goal.Wish, $"greeted, and then: {g.hud.goal.text}");
                // (Of all they could wish for: to know how a world looks.)
                for (int i = 0; i < 40; i++) { g.space.With(friend).helped = i; if (Wishes.Next(g, friend).kind == Wish.Kind.Look) break; }
                Talk("wish for");
                Talk("I will do it");
                g.talk.Close();
                Fly(g, 3f);
                var wish = g.space.wishes[0];
                Say(g.hud.goal.text.Contains("Look at"), $"promised: {g.hud.goal.text}. {g.hud.goalWay.text}");
                Leap(g.stars.all[wish.star]);
                Pilot(g.system.star.planets[wish.planet], 120f);
                Say(wish.done, "one looks at it: " + g.hud.events.Last);
                Leap(theirs);
                Wait(g, 60f, () => g.Speaker != null && g.Speaker.who == friend);
                if (g.Speaker is OtherShip other) g.talk.Open(other.who, false);
                Fly(g, 0.1f);
                Talk("It is done");
                Say(g.talk.On && g.space.wishes.Count == 0 && g.hud.At == SpaceHud.Goal.Ally, $"told: \"{g.talk.words}\", and then: {g.hud.goal.text}");
                // Against the Smother nobody should be alone.
                Talk("Join us");
                Say(g.smother.Allies == 1 && g.hud.At == SpaceHud.Goal.Wake, $"\"{g.talk.words}\", and then: {g.hud.goal.text}");
                g.talk.Close();
                Fly(g, 3f);
                // A world to wake, as the screen says; then a town, and an engine. (The shells for all of it are there.)
                g.space.shells = 4000f;
                for (int i = 0; i < 6 && g.hud.Target == null; i++) { Leap(g.stars.all.Where(s => g.map.InReach(s) && s != g.system.star && g.stars.Open(s.id).planets.Any(Waking.Can)).OrderBy(s => s.id * 37 % 101).First()); Fly(g, 3f); }
                var asleep = g.hud.Target;
                Say(asleep != null && Waking.Can(asleep), $"{g.hud.goal.text}: {g.hud.goalWay.text}");
                Down(g, asleep);
                g.Step(0.02f);
                Say(g.hud.goalWay.text.Contains("<b>T</b>"), $"landed: {g.hud.goal.text}. {g.hud.goalWay.text}");
                WakeUp(g, asleep);
                Say(g.hud.At == SpaceHud.Goal.Town, $"awake, and then: {g.hud.goal.text}. {g.hud.goalWay.text}");
                Say(g.worlds.Build(asleep) && Settle(g) && g.hud.At == SpaceHud.Goal.Engine, $"a town, and then: {g.hud.goal.text}. {g.hud.goalWay.text}");
                Off(g);
                Visit.atOnce = false;
                Fly(g, 0.1f);
                Say(g.HarborHere == asleep && g.hud.goalWay.text.Contains("<b>H</b>"), g.hud.goalWay.text);
                g.harbor.Open();
                g.harbor.Buy(Fitting.Engine);
                g.harbor.Close();
                Fly(g, 3f);
                Say(g.hud.At == SpaceHud.Goal.Burn && g.hud.goalWay.text != "", $"the engine is better, and then: {g.hud.goal.text}. {g.hud.goalWay.text}");
                // (It has come here, so that nobody must fly to the far side of the stars.)
                var held = g.system.star.planets.First(p => p.people < 0 && p.houses == 0 && !p.home && g.MayLand(p));
                g.smother.Take(held, 1);
                Fly(g, 0.5f);
                Say(g.hud.goalWay.text.Contains(held.name), $"it takes a world here: {g.hud.goalWay.text}");
                Down(g, held);
                g.Step(0.02f);
                Say(g.hud.goalWay.text.Contains("left mouse button"), $"landed: {g.hud.goal.text}. {g.hud.goalWay.text}");
                g.visit.explore.smother.knot.Hit(99f, g.visit.explore.You, Weapon.Lance);
                Say(held.felt == 0 && g.hud.At == SpaceHud.Goal.Band, $"burnt, and then: {g.hud.goal.text}");
                Off(g);
                Visit.atOnce = false;
                Fly(g, 3f);
                // To the pirates, as the screen says, and there a fight.
                Say(g.hud.goalWay.text.Contains("They live at"), g.hud.goalWay.text);
                var bandits = g.peoples.all.Where(q => q.temper == Temper.Pirates).SelectMany(q => g.peoples.StarsOf(q)).First(s => g.hud.goalWay.text.Contains("They live at " + s.name + "."));
                Leap(bandits);
                Wait(g, 60f, () => g.skies.fighting);
                Say(g.skies.fighting, "they come: " + g.hud.events.Last);
                { float t = 0f; for (; t < 240f && g.space.bands == 0 && g.skies.tow <= 0f; t += 0.025f) { f.LetGo(); Chase(g); g.Step(0.025f); }
                f.LetGo();
                g.skies.held = false;
                Say(g.space.bands > 0 && g.hud.At >= SpaceHud.Goal.Towns, $"beaten in {t:0} seconds, shield {g.shield:0%}, hull {g.hull:0%}: {g.hud.goal.text}"); }
                Fly(g, 3f);
                Say(g.hud.goal.text.Contains("1 of 3") && g.hud.goalWay.text != "", $"{g.hud.goal.text}: {g.hud.goalWay.text}");
                // (Two more towns, as if they had been built.)
                foreach (var q in g.stars.all.Skip(20).SelectMany(s => g.stars.Open(s.id).planets).Where(Waking.Can).Take(2)) { g.space.changed.Add(new Change { key = q.Key, air = 1f, warmth = 1f, water = 1f, life = 1f, houses = 5, grows = 30f, landed = true, town = new Vector2(0f, -90f) }); g.hud.Settled(); }
                Fly(g, 3f);
                Say(g.hud.At == SpaceHud.Goal.Heart && g.hud.goalWay.text != "", $"three towns, and then: {g.hud.goal.text}. {g.hud.goalWay.text}");
                // (How its heart is put out: see CheckSmotherGround.)
                g.smother.Free(g.worlds.Plan(g.smother.Heart));
                Fly(g, 0.5f);
                Say(g.hud.At == SpaceHud.Goal.Free && g.hud.Target == null && !arrow.gameObject.activeSelf, "its heart is out, and then: " + g.hud.goal.text);
                Say(!File.Exists(SaveGame.FilePath), "nothing of it was saved");
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Debug.Log("[Spork] flight check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        // ---------- The cockpit ----------

        static CreatureDesign Pilot(string how)
        {
            var d = CreatureDesign.Starter();
            d.parts.RemoveAll(p => CreaturePartCatalog.Get(p.id)?.grab == true);
            if (how == "arms") d.AddPair("arms", 0.78f, 100f);
            if (how == "none") d.legs.Clear();
            return d;
        }

        /// Check: zooming in ends in the cockpit and out behind the ship again, for every hull, a tiny and a huge one and one of blocks; the window
        /// is free; hands or feet are on the wheel and stay there while it turns; the lamps tell how whole the ship is.
        [MenuItem("Spork/Check Cockpit")]
        public static void CheckCockpit()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] cockpit: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                var ships = new List<(string name, Design d)>();
                for (int i = 0; i < DesignParts.Arks.Length; i++) ships.Add((DesignParts.Arks[i].name, ShipOf(i, Color.HSVToRGB(i / 8f, 0.6f, 0.9f), "ship-fans", "ship-kettles", "ship-lookout")));
                foreach (var (name, d) in ships.Concat(OddShips().ToList()).ToList())
                {
                    var g = OpenSpaceStage(d);
                    Say(g.space.ship.name == d.name && g.ship.design.body == d.body, $"{name}: it is your own ship ({g.ship.Size.x * 2f:0} x {g.ship.Size.y:0} x {g.ship.Size.z * 2f:0} m)");
                    var room = g.cam.WorldToViewportPoint(Vector3.zero);
                    float big = g.view.len / g.cam.transform.position.magnitude;
                    Say(room.z > 0f && Mathf.Abs(room.x - 0.5f) < 0.1f && room.y > 0.1f && room.y < 0.6f && big > 0.4f && big < 0.8f, $"{name}: whole in the picture ({room.y:0.00} up, {big:0.00})");
                    int clicks = 0;
                    for (; clicks < 40 && !g.view.wantInside; clicks++) { g.view.Zoom(1f); Fly(g, 0.1f); }
                    float dark = 0f;
                    bool both = false;
                    for (float t = 0f; t < 1.6f; t += 0.02f) { g.Step(0.02f); dark = Mathf.Max(dark, g.view.Dark); both |= g.cockpit.gameObject.activeSelf == g.ship.gameObject.activeSelf; }
                    Say(g.view.inside >= 1f && g.cockpit.gameObject.activeSelf && !g.ship.gameObject.activeSelf && dark > 0.9f && !both, $"{name}: {clicks} clicks nearer you sit inside, and the hull went by in the dark");
                    Say(g.cam.transform.position.magnitude < 0.02f && Quaternion.Angle(g.cam.transform.rotation, g.Deck) < 1f && g.cam.nearClipPlane < 0.1f, $"{name}: your eyes are where the room was made for them");
                    g.view.Zoom(-1f);
                    Fly(g, 2f);
                    Say(g.view.inside <= 0f && g.ship.gameObject.activeSelf && !g.cockpit.gameObject.activeSelf && g.cam.transform.position.magnitude > g.view.len * 0.7f, $"{name}: and out again");
                    for (int i = 0; i < 40; i++) g.view.Zoom(-1f);
                    Fly(g, 2f);
                    Say(Mathf.Abs(g.view.distance - g.view.Most) < 1f, $"{name}: not farther than {g.view.Most:0} m");
                }
                foreach (var (how, grip) in new[] { ("arms", Cockpit.Grip.Arms), ("feet", Cockpit.Grip.FrontFeet), ("none", Cockpit.Grip.Straps) })
                {
                    var g = OpenSpaceStage(null, Pilot(how));
                    g.view.wantInside = true;
                    g.view.Snap();
                    g.Step(0.02f);
                    var c = g.cockpit;
                    Say(c.grip == grip, $"with {how}: held by {c.grip}");
                    float off = 0f;
                    void Look() { for (int i = 0; i < 2; i++) off = Mathf.Max(off, (c.Hand(i) - c.Place(i)).magnitude); }
                    foreach (var way in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down }) for (int i = 0; i < 40; i++) { g.flight.LetGo(); g.flight.steer = way; g.Step(0.02f); Look(); }
                    if (grip != Cockpit.Grip.Straps) Say(off < 0.12f, $"with {how}: they stay on the wheel ({off:0.000} m off at most)");
                    g.flight.LetGo();
                    var rest = c.wheel.localRotation;
                    Fly(g, 0.6f, h => h.steer = Vector2.right);
                    float turn = Mathf.DeltaAngle(0f, (Quaternion.Inverse(rest) * c.wheel.localRotation).eulerAngles.z);
                    Say(turn < -5f, $"with {how}: the wheel turns with the ship ({turn:0} degrees)");
                    // Nothing hides the window's middle.
                    Fly(g, 1f);
                    bool free = true;
                    foreach (var r in c.GetComponentsInChildren<Renderer>()) if (r.enabled && r.name != "room")
                    {
                        var v = g.cam.WorldToViewportPoint(r.bounds.max);
                        if (g.cam.WorldToViewportPoint(r.transform.position).y > 0.62f) free = false;
                    }
                    Say(free, $"with {how}: the view ahead is free");
                }
                Say(Cockpit.Lit(1f) == 5 && Cockpit.Lit(0.5f) == 3 && Cockpit.Lit(0.01f) == 1 && Cockpit.Lit(0f) == 0, "five lamps when whole, one as long as anything is left, none after that");
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            Debug.Log("[Spork] cockpit check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Ships that are unlike the plain ones: with every sail and engine there is, and of blocks.
        static IEnumerable<(string, Design)> OddShips()
        {
            var all = ShipOf(2, new Color(0.95f, 0.72f, 0.25f), DesignParts.Ships.Where(p => p.slot != PartSlot.Body).Select(p => p.id).ToArray());
            all.name = "Everything";
            yield return ("everything on it", all);
            // One small block with an engine, and a heap of big ones.
            var v = new GameObject("try").AddComponent<VehicleBody>();
            foreach (var (name, size, many) in new[] { ("one small block", 0.6f, 1), ("a heap of blocks", 1.6f, 9) })
            {
                var d = new Design { kind = 3, name = name, main = new Color(0.55f, 0.75f, 0.95f) };
                d.parts.Add(new DesignPart { id = "block-long", free = true, placed = true, twin = true, key = 1, size = size });
                for (int i = 1; i < many; i++) SetOn(v, d, DesignParts.Blocks[i % DesignParts.Blocks.Length].id, d.parts[(i - 1) / 2], new[] { Vector3.right, Vector3.back, Vector3.up, Vector3.forward }[i % 4], true, size * 0.8f);
                SetOn(v, d, "ship-kettles", d.parts[0], Vector3.back, true, size);
                yield return (name, d);
            }
            Object.DestroyImmediate(v.gameObject);
        }

        // ---------- The way in ----------

        /// Check: the word in the tribe, war and modern war stage; with your own ship, a half finished one and none; nothing is saved; and games saved
        /// in the older stages still open there.
        [MenuItem("Spork/Check Space Start")]
        public static void CheckSpaceStart()
        {
            int fails = 0;
            void Say(bool ok, string what) { if (!ok) fails++; Debug.Log("[Spork] space start: " + (ok ? "ok    " : "WRONG ") + what); }
            try
            {
                Say(EditorBuildSettings.scenes.Any(s => s.path == SpaceScenePath && s.enabled), "the scene is in the game");
                foreach (var n in new[] { "Globe", "GlobeAir", "GlobeRing", "SpaceDust" })
                {
                    var m = Spork.Cell.Sea.Look(n);
                    Say(m != null && m.shader.isSupported && !ShaderUtil.ShaderHasError(m.shader), "the material " + n + " is there and works");
                }
                SpaceStageGame Opened(string from)
                {
                    bool waits = StageHandoff.SpaceWaiting;
                    Say(MainMenu.LastLoad == StageHandoff.SpaceScene && waits, $"{from}: typing {SpaceStageGame.Code} opens the space stage");
                    string saved = File.Exists(SaveGame.FilePath) ? File.ReadAllText(SaveGame.FilePath) : "";
                    var g = StartStage<SpaceStageGame>(SpaceScenePath);
                    Fly(g, 2f);
                    g.pause.Open();
                    g.pause.GoToMenu();
                    Say(g.trial && (File.Exists(SaveGame.FilePath) ? File.ReadAllText(SaveGame.FilePath) : "") == saved, $"{from}: only to look at, the saved game is as it was");
                    Say(!StageHandoff.SpaceWaiting, $"{from}: and the hand-off is used up");
                    return g;
                }
                void Type(System.Action<char> to) { MainMenu.LastLoad = ""; foreach (char c in SpaceStageGame.Code) to(c); }

                SaveGame.pathOverride = TestSavePath(true);
                AutoSave.On = false;
                var tribe = OpenTribeStage();
                Type(tribe.TypeForCheck);
                var s = Opened("the tribe stage");
                Say(s.space.ship.Ship && s.space.ship.Missing() == null && s.space.shells <= SpaceSave.MostShells, "the tribe stage: with the plain first ship, " + s.space.ship.name);

                var d = WarStageGame.OnItsOwn(1);
                d.war.discovered = true;
                d.creature.name = "Wanderer";
                StageHandoff.StoreWar(d, true);
                var war = StartStage<WarStageGame>(WarScenePath);
                Type(war.TypeForCheck);
                s = Opened("the war stage");
                Say(s.data.creature.name == "Wanderer" && s.space.ship.main == TribeColours.All[s.data.war.colour], "the war stage: with your creature, and a ship in your color");

                var modern = OpenModernStage(1, false);
                var own = ShipOf(1, new Color(0.9f, 0.3f, 0.6f), "ship-leaves", "ship-rockets", "ship-dome");
                own.name = "Mine";
                modern.data.modern.ships.Clear();
                modern.data.modern.ships.Add(own);
                modern.Shells = 250000f;
                Type(modern.Typed);
                s = Opened("the modern war stage");
                Say(JsonUtility.ToJson(s.space.ship) == JsonUtility.ToJson(own), "the modern war stage: it is your own ship, as you made it");
                Say(s.space.shells == SpaceSave.MostShells, "and of 250,000 shells you bring 10,000");
                var half = new Design { kind = 3, name = "Half", main = Color.red };
                Say(SpaceSave.Of(new SaveData { map = 1, war = d.war, modern = new ModernSave { version = 1, ships = { half } } }).ship.Missing() == null, "a ship that isn't finished stays at home: you fly the plain one");
                Say(SpaceSave.Of(new SaveData()).ship.Missing() == null, "even without any game before it there is a ship");

                // The real way: the ending's card, and later the pause panel; everything goes along, and is saved.
                AutoSave.On = true;
                SaveGame.pathOverride = TestSavePath(true);
                modern = OpenModernStage(1, false);
                modern.trial = false;
                modern.data.creature.name = "Traveler";
                own.name = "Real";
                modern.data.modern.ships.Clear();
                modern.data.modern.ships.Add(own);
                Say(!Paused(modern.pause), "before you flew there is no way to space in the pause panel");
                modern.Flown();
                Say(Paused(modern.pause), "afterwards there is: Space");
                bool Paused(Spork.Menu.PausePanel p) { p.Open(); bool on = p.more.Exists(b => b.name == "Space" && b.gameObject.activeSelf); p.Close(); return on; }
                MainMenu.LastLoad = "";
                modern.pause.Open();
                modern.pause.more.Find(b => b.name == "Space").onClick.Invoke();
                Say(MainMenu.LastLoad == StageHandoff.SpaceScene && StageHandoff.SpaceWaiting, "and it opens the space stage");
                Say(SaveGame.Read()?.stage == StageHandoff.ModernScene, "the modern war is saved before");
                var real = StartStage<SpaceStageGame>(SpaceScenePath);
                Say(!real.trial && real.pause.saveButton.interactable && real.data.creature.name == "Traveler" && real.space.ship.name == "Real", "it is your real game, with your own ship");
                Fly(real, AutoSave.First + 0.5f);
                Say(real.autoSave.saves == 1 && SaveGame.Read()?.stage == StageHandoff.SpaceScene, "a few seconds later it has saved itself");
                Fly(real, 6f, h => { h.steer = new Vector2(0.6f, 0.3f); h.gas = 1f; });
                real.pause.Open();
                real.pause.Save();
                Say(real.pause.savedText.text == "Game saved!", real.pause.savedText.text);
                var (at, way) = (real.flight.at, real.flight.Forward);
                var again = PressContinue();
                Say(again.scene == StageHandoff.SpaceScene && again.words.Contains("Space stage") && again.words.Contains("Traveler"), "the menu says: " + again.words.Replace("\n", " "));
                real = StartStage<SpaceStageGame>(SpaceScenePath);
                Say(!real.trial && (real.flight.at - at).magnitude < 5f && Vector3.Angle(real.flight.Forward, way) < 2f, $"Continue: at the same spot ({(real.flight.at - at).magnitude:0.0} m off), looking the same way");
                MainMenu.LastLoad = "";
                real.pause.Open();
                real.pause.more.Find(b => b.name == "Your world").onClick.Invoke();
                Say(MainMenu.LastLoad == StageHandoff.ModernScene && StageHandoff.ModernWaiting, "Your world opens the modern war");
                modern = StartStage<ModernWarGame>(ModernScenePath);
                Say(!modern.trial && modern.data.modern.ended && modern.data.creature.name == "Traveler" && modern.data.space.Begun && Paused(modern.pause), "it is the same game, and space is still there");
                float x = modern.data.space.at.x;
                modern.FlyOn();
                real = StartStage<SpaceStageGame>(SpaceScenePath);
                Say(Mathf.Abs(real.space.at.x - x) < 1f && !real.trial, "and back in space you are where you were");
                AutoSave.On = false;
                SaveGame.pathOverride = TestSavePath(true);

                // Saved in the older stages: Continue goes there as ever.
                foreach (var stage in new[] { StageHandoff.CreatureScene, StageHandoff.TribeScene, StageHandoff.WarScene, StageHandoff.ModernScene })
                {
                    var save = WarStageGame.OnItsOwn(1);
                    save.stage = stage;
                    SaveGame.Write(save);
                    var opened = PressContinue();
                    Say(opened.scene == stage, $"a game saved in {stage} opens there: {opened.words.Replace("\n", " ")}");
                }
            }
            catch (System.Exception e) { fails++; Debug.LogException(e); }
            finally { SaveGame.pathOverride = TestSavePath(true); }
            Debug.Log("[Spork] space start check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        // ---------- Pictures ----------

        static void Shot(SpaceStageGame g, string name, bool hud = false)
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            g.hud.canvas.enabled = hud;
            g.cam.aspect = 16f / 9f;
            // (The screen has another size now.)
            if (hud) { UiKit.CaptureWith(g.hud.canvas, g.cam); Canvas.ForceUpdateCanvases(); g.hud.Step(0f); }
            Object.FindAnyObjectByType<Finish>().sky.Whole();
            if (g.visit == null) g.StepLook(0f);
            for (int i = 0; i < 2; i++) Render(g.cam, Path.Combine(outDir, name + ".png"), 1920, 1080);
        }

        /// Everything one sees while flying.
        public static void SpacePictures()
        {
            var g = OpenSpaceStage();
            var f = g.flight;
            Fly(g, 0.5f);
            Shot(g, "space-0-begin", true);
            Fly(g, 1.2f, h => { h.steer = new Vector2(1f, 0.3f); });
            Shot(g, "space-1-turn");
            g.hud.lessons.End();
            Fly(g, 3f, h => h.boost = true);
            Shot(g, "space-2-boost", true);
            Vector3 Sun(PlanetPlan p) => -p.at.normalized;
            void Over(PlanetPlan p, float far, Vector3 side, string name, bool hud = false, float up = 0.1f, float look = 0f)
            {
                var away = side.normalized;
                var at = p.at + away * (p.radius + far);
                var along = Vector3.ProjectOnPlane(Vector3.Cross(away, Vector3.up) + Vector3.up * up, away).normalized;
                PutShip(g, at, look > 0f ? Vector3.Lerp(at + along * 1000f, p.at, look) : at + along * 1000f, look > 0f ? Vector3.up : away);
                Fly(g, 0.1f);
                Shot(g, name, hud);
            }
            foreach (var p in g.system.star.planets)
            {
                var side = Sun(p) + Vector3.Cross(Sun(p), Vector3.up) * 0.75f + Vector3.up * 0.25f;
                string n = "space-planet-" + p.index;
                Over(p, p.radius * 2.6f, side, n + "a", p.index == 1, 0f, 0.999f);
                Over(p, Mathf.Max(60f, p.radius * 0.1f), side, n + "b");
            }
            Over(g.Home, 500f, -Sun(g.Home) + Vector3.Cross(Sun(g.Home), Vector3.up) * 0.8f, "space-night", false, 0f, 0.6f);
            PutShip(g, Vector3.back * 3400f + Vector3.up * 300f, Vector3.zero, Vector3.up);
            Shot(g, "space-sun");
            Debug.Log("[Spork] space pictures done");
        }

        /// The cockpit with all sorts of pilots and ships, and going in.
        public static void CockpitPictures()
        {
            int n = 0;
            foreach (var (how, d) in new[] { ("arms", (Design)null), ("feet", ShipOf(3, new Color(0.93f, 0.4f, 0.32f), "ship-fans", "ship-kettles", "ship-lookout")), ("none", ShipOf(1, new Color(0.35f, 0.65f, 0.4f), "ship-fans", "ship-kettles", "ship-lookout")) })
            {
                var g = OpenSpaceStage(d, Pilot(how));
                g.hud.lessons.End();
                if (n == 0)
                {
                    for (int i = 0; i < 12; i++) g.view.Zoom(1f);
                    for (int i = 0; i < 5; i++) { Fly(g, i == 0 ? 0.35f : 0.24f); Shot(g, "cockpit-in-" + i, true); }
                }
                g.view.wantInside = true;
                g.view.Snap();
                Fly(g, 0.3f);
                Shot(g, "cockpit-" + how, n == 0);
                Fly(g, 0.5f, h => h.steer = new Vector2(1f, 0.4f));
                Shot(g, "cockpit-" + how + "-turn");
                g.view.looking = true;
                g.view.Look(new Vector2(70f, -14f));
                Fly(g, 0.1f);
                Shot(g, "cockpit-" + how + "-side");
                g.view.Look(new Vector2(-70f, -16f));
                Fly(g, 0.1f);
                Shot(g, "cockpit-" + how + "-down");
                n++;
            }
            Debug.Log("[Spork] cockpit pictures done");
        }

        /// One planet of every kind, and of every landform.
        public static void PlanetPictures()
        {
            var g = OpenSpaceStage();
            var star = new Star { name = "sheet", reach = 90000f };
            for (int i = 0; i < 24; i++)
            {
                var p = PlanetPlan.Of((PlanetKind)(i % 12), (Landform)((i * 5 + i / 12 * 3) % 8), 100 + i);
                p.radius = 420f;
                (p.star, p.index, p.name) = (0, i, "p" + i);
                p.at = new Vector3((i % 6 - 2.5f) * 1050f, (1.5f - i / 6) * 1050f, 9000f);
                star.planets.Add(p);
            }
            Object.DestroyImmediate(g.system.gameObject);
            g.system = StarSystem.Make(star, g.system.sunlight ?? GameObject.Find("Sun").GetComponent<Light>());
            foreach (var p in star.planets) foreach (var r in g.system.Of(p).GetComponentsInChildren<Renderer>()) r.sharedMaterial.SetVector("_Light", new Vector3(-0.6f, 0.5f, -0.75f).normalized);
            g.ship.transform.localScale = Vector3.zero;
            PutShip(g, new Vector3(0f, 0f, 9000f - 4700f), Vector3.forward * 9000f, Vector3.up);
            Shot(g, "space-kinds");
            foreach (int i in new[] { 0, 2, 3, 4, 5, 6, 8, 9, 10, 11, 13, 19 })
            {
                var p = star.planets[i];
                PutShip(g, p.at + new Vector3(-0.35f, 0.35f, -1f).normalized * (p.radius + 70f), p.at + new Vector3(0.3f, 0.9f, -1f).normalized * p.radius, Vector3.back);
                g.view.want = g.view.distance = 5f;
                Shot(g, "space-near-" + i);
            }
            Debug.Log("[Spork] planet pictures done");
        }
    }
}

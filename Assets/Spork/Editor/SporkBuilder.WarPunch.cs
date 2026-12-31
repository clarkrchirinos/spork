using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Gameplay;
using Spork.TribeStage;
using Spork.UI;
using Spork.WarStage;
using UnityEditor;
using UnityEngine;

namespace Spork.EditorTools
{
    /// Your fist (V), the spears that are thrown, and a taken camp in your colour: their check and their pictures.
    public static partial class SporkBuilder
    {
        /// How many things in this camp are painted in a colour (its flag's cloth and whoever is there left out).
        static int PaintedIn(Camp camp, Color c) => camp.root.GetComponentsInChildren<Renderer>(true).Count(r => (camp.cloth == null || !r.transform.IsChildOf(camp.cloth)) && r.GetComponentInParent<CreatureBody>(true) == null && PowderHut.Painted(r, out var a) && Mathf.Abs(a.r - c.r) + Mathf.Abs(a.g - c.g) + Mathf.Abs(a.b - c.b) < 0.02f);

        [MenuItem("Spork/Check Punch")]
        public static void CheckPunch()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                Random.InitState(4);
                var war = OpenOutside();
                var p = war.player;
                war.camps.squad.StayHome();
                void Run(float secs, System.Action each = null) { for (float t = 0f; t < secs; t += dt) { each?.Invoke(); war.Step(dt); } }
                void Punch() { p.punchPressed = true; war.Step(dt); }

                // ---------- The fist ----------
                war.camps.Disband();
                Run(1f);
                int shots = war.shooting.fired;
                Punch();
                float furthest = 0f;
                Run(0.2f, () => furthest = Mathf.Max(furthest, war.punch.Out));
                Expect($"V punches out in front of you ({furthest:0.0} of the way)", war.punch.thrown == 1 && furthest > 0.9f && war.punch.landed == 0);
                p.punchPressed = true; p.shootPressed = true;
                war.Step(dt);
                Expect("no second punch and no shot while it is out", war.punch.thrown == 1 && war.shooting.fired == shots);
                Run(0.7f);
                Punch();
                Expect("then you can punch again", war.punch.thrown == 2);
                Run(1f);
                // Three quick ones: a round ball that goes straight away from your eyes, each the same.
                float aside = 0f, first = 9f, last = 0f, back = 0f;
                int outs = 0, was_ = war.punch.thrown;
                for (int k = 0; k < 3; k++)
                {
                    Punch();
                    float prev = -9f;
                    while (war.punch.since < Spork.WarStage.Punch.Gap)
                    {
                        war.Step(dt);
                        if (!war.punch.FistOut || war.hands.grip == GunHands.Grip.Shoulder) continue;
                        var at = war.hands.transform.InverseTransformPoint(war.hands.fist.position);
                        outs++;
                        aside = Mathf.Max(aside, Mathf.Abs(at.x), Mathf.Abs(at.y + 0.17f));
                        (first, last) = (Mathf.Min(first, at.z), Mathf.Max(last, at.z));
                        if (war.punch.since < Spork.WarStage.Punch.Lands) { back = Mathf.Max(back, prev - at.z); prev = at.z; }
                    }
                }
                Expect($"every punch goes straight out: from {first:0.00} to {last:0.00} m before your eyes, {aside:0.000} m to the side ({outs} moments)", war.punch.thrown == was_ + 3 && (war.hands.grip == GunHands.Grip.Shoulder || outs > 40 && aside < 0.002f && last > 0.85f && first < 0.3f && back <= 0f));
                var ball = war.hands.fist.GetComponentsInChildren<MeshFilter>(true);
                var radii = ball[0].sharedMesh.vertices.Select(v => v.magnitude).ToList();
                Expect("your fist is a plain round ball", ball.Length == 1 && radii.Max() - radii.Min() < 0.002f);
                Expect("the key is not told any more", !war.hud.GetComponentsInChildren<UnityEngine.UI.Text>(true).Any(t => t.text.Contains("<b>V</b>")));

                var camp = war.camps.all[0];
                var s = camp.soldiers.First(x => !x.leader);
                void Front(float far) { StandOff(war, s.at, far); LookAt(war, s.Middle); }
                Front(6f);
                float before = s.health;
                Punch();
                Run(0.3f);
                Expect("from 6 m away it meets nobody", s.health == before);
                Run(0.5f, () => p.health = 100f);
                s.Again();
                before = s.health;
                Front(s.wide + 1.3f);
                float off = Flat(s.at - p.transform.position).magnitude;
                Punch();
                Run(0.35f);
                float now = Flat(s.at - p.transform.position).magnitude;
                Expect($"close by it hurts ({before - s.health:0}) and shoves them back ({now - off:0.0} m)", Mathf.Approximately(before - s.health, Spork.WarStage.Punch.Hurts) && now > off + 0.25f && war.finder.Stands(s.at));
                s.Again();
                before = s.health;
                Front(s.wide + 1.3f);
                p.yaw += 180f;
                Punch();
                Run(0.3f);
                Expect("behind you it meets nobody", s.health == before);
                Run(0.5f, () => p.health = 100f);
                s.Again();
                before = s.health;
                p.gunAway = true;
                Run(0.6f, () => p.health = 100f);
                s.Again();
                before = s.health;
                Front(s.wide + 1.3f);
                Punch();
                Run(0.13f);
                Expect("with your gun away you see your fist, and it works too", s.health < before && (war.hands.grip == GunHands.Grip.Shoulder || war.hands.body.gameObject.activeSelf && !war.hands.gun.gameObject.activeSelf));
                Run(1f, () => p.health = 100f);
                p.gunAway = false;

                // ---------- Your colour ----------
                AutoSave.On = true;
                var data = WarStageGame.OnItsOwn(0);
                data.war.discovered = true;
                data.war.GunOf(GunType.Pistol);
                data.war.guns[0] = GunDesign.Ready(GunType.Pistol, TribeColours.All[data.war.colour]);
                StageHandoff.StoreWar(data, false);
                war = StartStage<WarStageGame>(WarScenePath);
                war.camps.squad.StayHome();
                war.camps.Disband();
                p = war.player;
                foreach (var c in new[] { 0, 1, 2 }.Select(i => war.camps.all[i]))
                {
                    var theirs = c.colour;
                    int had = PaintedIn(c, theirs), mine = PaintedIn(c, war.Colour);
                    foreach (var x in c.soldiers) x.Hit(9999f, p.transform.position, x.Middle);
                    c.reserve.Off();
                    p.health = 100f;
                    p.Stand(war.Ground(c.flagAt + Vector3.forward * 1.2f), 0f);
                    Run(Soldier.DownFor + 0.3f, () => p.health = 100f);
                    int still = PaintedIn(c, theirs);
                    p.usePressed = true;
                    war.Step(dt);
                    Run(0.4f);
                    int early = PaintedIn(c, theirs);
                    if (c.index == 0)
                    {
                        // The view flies up over it, nothing else happens, and it comes back.
                        var v = war.view;
                        Vector3 stands = p.transform.position;
                        while (v.t < 2.6f) war.Step(dt);
                        var to = war.cam.WorldToViewportPoint(c.at);
                        float high = war.cam.transform.position.y - c.at.y;
                        Expect($"the view goes up over the camp ({high:0} m up), with all of it in view", high > 6f && to.z > 0f && to.x > 0.2f && to.x < 0.8f && to.y > 0.15f && to.y < 0.85f && !war.hands.gameObject.activeSelf);
                        p.move = Vector2.up;
                        while (war.view != null) war.Step(dt);
                        Expect($"after {v.t:0.0} s it is back in your eyes, and you stand where you were", (p.transform.position - stands).magnitude < 0.05f && (war.cam.transform.position - p.Eye).magnitude < 0.15f && war.hands.gameObject.activeSelf && war.hud.shots.gameObject.activeSelf);
                        p.move = Vector2.zero;
                    }
                    else if (c.index == 1)
                    {
                        Run(1f);
                        p.usePressed = true;
                        float skipped = 0f;
                        while (war.view != null) { war.Step(dt); skipped += dt; }
                        Expect($"E goes on at once ({skipped:0.0} s)", skipped < 1.3f);
                    }
                    Run(5f, () => p.health = 100f);
                    PassView(war);
                    int left = PaintedIn(c, theirs), got = PaintedIn(c, war.Colour);
                    Expect($"camp {c.index + 1}: {had} things in their colour, all still so before and just after you take the flag ({still}, {early}); then {left} are left and {got} are in yours (before: {mine})", had >= 4 && still == had && early == had && left == 0 && got == had + mine && c.Repainted);
                }
                PressContinue();
                war = StartStage<WarStageGame>(WarScenePath);
                p = war.player;
                for (int i = 0; i < 5; i++) war.Step(dt);
                Expect("Continue: they are in your colour at once", war.camps.all.All(c => c.taken && c.Repainted && PaintedIn(c, c.colour) == 0));

                AutoSave.On = false;

                // ---------- Thrown spears ----------
                war = OpenOutside();
                p = war.player;
                war.camps.squad.StayHome();
                var one = war.camps.roam.First(c => c.soldiers.Count == 1 && StandOff(war, c.at, 12f));
                var a = one.soldiers[0];
                int thrown = 0, hits = 0;
                float drawn = 0f;
                bool empty = false;
                for (int round = 0; round < 6; round++)
                {
                    war.camps.Again();
                    a.PutAt(one.at, 0f);
                    StandOff(war, one.at, 12f);
                    p.health = 100f;
                    a.Alarm(p.transform.position);
                    int was = a.tosses;
                    float d = 0f;
                    for (float t = 0f; t < 4f && a.tosses == was; t += dt) { if (a.Tossing) d += dt; war.Step(dt); }
                    if (a.tosses == was) continue;
                    thrown++;
                    drawn = Mathf.Max(drawn, d);
                    empty |= !a.HasSpear && !a.gun.gameObject.activeSelf;
                    p.health = 100f;
                    for (float t = 0f; t < 1.6f && p.health >= 100f && war.camps.thrown.Any(x => x.stuck < 0f); t += dt) war.Step(dt);
                    if (p.health < 100f) { hits++; Expect($"it takes {100f - p.health:0} of your health", 100f - p.health <= ThrownSpear.Hurts + 0.1f); }
                }
                Expect($"from 12 m they throw their spear ({thrown} of 6 times), drawing back for {drawn:0.00} s first", thrown >= 5 && drawn > 0.6f);
                Expect($"standing still you are mostly hit ({hits})", hits >= thrown / 2);
                Expect("then its hands are empty", empty);
                int missed = 0, tries = 0;
                for (int round = 0; round < 6; round++)
                {
                    war.camps.Again();
                    a.PutAt(one.at, 0f);
                    StandOff(war, one.at, 12f);
                    p.health = 100f;
                    a.Alarm(p.transform.position);
                    int was = a.tosses;
                    for (float t = 0f; t < 4f && a.tosses == was; t += dt) war.Step(dt);
                    if (a.tosses == was) continue;
                    tries++;
                    // One step aside the moment it leaves the hand.
                    float side = war.Free(p.transform.position + Quaternion.Euler(0f, p.yaw, 0f) * Vector3.right * 2.5f, 0.5f) ? 1f : -1f;
                    for (float t = 0f; t < 1.4f && war.camps.thrown.Any(x => x.stuck < 0f); t += dt) { p.move = new Vector2(side, 0f); war.Step(dt); }
                    p.LetGo();
                    if (p.health >= 100f) missed++;
                }
                Expect($"whoever steps aside gets away ({missed} of {tries})", tries >= 4 && missed >= tries - 1);
                Expect("the spears stick in the ground", war.camps.thrown.Count > 0 && war.camps.thrown.All(x => x.stuck >= 0f));
                Run(Soldier.NextSpear + 0.2f, () => p.health = 100f);
                Expect("and it has another one after a while", a.HasSpear || a.tosses > 0);
                war.camps.Again();
                Expect("beaten yourself, no spears are left lying about", war.camps.thrown.Count == 0);
                // A fist stops a throw.
                a.PutAt(one.at, 0f);
                StandOff(war, one.at, 12f);
                a.Alarm(p.transform.position);
                for (float t = 0f; t < 4f && !a.Tossing; t += dt) war.Step(dt);
                bool drew = a.Tossing;
                a.Shove(p.transform.position);
                Expect("a shove stops a throw", drew && !a.Tossing);
            }
            finally { AutoSave.On = false; SaveGame.pathOverride = null; Time.timeScale = 1f; AudioListener.pause = false; Island.Use(0); }
            Debug.Log("[Spork] punch check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures: the fist, a spear on its way, and a camp that takes on your colour (108a and on).
        public static void RenderPunchPreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            foreach (var f in Directory.GetFiles(outDir, "108*.png")) File.Delete(f);
            const float dt = 1f / 60f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                Random.InitState(5);
                var war = OpenOutside();
                war.camps.squad.StayHome();
                var p = war.player;
                int n = 0;
                void Run(float secs) { for (float t = 0f; t < secs; t += dt) { p.health = 100f; war.Step(dt); } }
                void Shoot(string what, Canvas other = null)
                {
                    var c = other != null ? other : war.hud.canvas;
                    UiKit.CaptureWith(c, war.cam);
                    Canvas.ForceUpdateCanvases();
                    string file = Path.Combine(outDir, $"108{(char)('a' + n++)}-{what}.png");
                    for (int i = 0; i < 2; i++) { war.Tidy(0f); Render(war.cam, file); }
                    c.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                void Strike() { p.punchPressed = true; for (int i = 0; i < 11; i++) war.Step(dt); }
                Run(1f);
                Strike();
                Shoot("fist");
                foreach (int early in new[] { 6, 9, 10 })
                    for (int swing = 0; swing < 2; swing++)
                    {
                        while (war.punch.since < Spork.WarStage.Punch.Gap) war.Step(dt);
                        p.punchPressed = true;
                        for (int i = 0; i < early; i++) war.Step(dt);
                        Shoot($"out-{early}-{swing}");
                    }
                var camp = war.camps.all[0];
                var s = camp.soldiers.First(x => !x.leader);
                StandOff(war, s.at, s.wide + 1.4f);
                LookAt(war, s.Middle);
                Run(0.6f);
                Strike();
                Shoot("fist-hits");
                Run(0.45f);
                Shoot("dizzy");
                p.punchPressed = true;
                for (int i = 0; i < 11; i++) war.Step(dt);
                Shoot("second-hits");
                p.gunAway = true;
                Run(1f);
                Strike();
                Shoot("fist-alone");
                p.gunAway = false;
                war.camps.Again();
                var one = war.camps.roam.First(c => c.soldiers.Count == 1 && StandOff(war, c.at, 9f));
                var a = one.soldiers[0];
                a.Alarm(p.transform.position);
                for (int i = 0; i < 300 && !a.Tossing; i++) { p.health = 100f; war.Step(dt); }
                Run(0.5f);
                LookAt(war, a.Middle);
                war.Step(dt);
                Shoot("draws-back");
                for (int i = 0; i < 300 && war.camps.thrown.Count == 0; i++) { p.health = 100f; war.Step(dt); }
                Run(0.12f);
                Shoot("spear-flies");
                war.camps.Disband();
                war.camps.Again();
                p.Stand(war.Ground(camp.flagAt + (camp.at - camp.flagAt).normalized * -1f), 0f);
                StandOff(war, camp.at, 15f);
                Run(0.3f);
                Shoot("camp-theirs");
                foreach (var x in camp.soldiers) x.Hit(9999f, p.transform.position, x.Middle);
                camp.reserve.Off();
                var stood = p.transform.position;
                float yaw = p.yaw, pitch = p.pitch;
                Run(Soldier.DownFor + 0.3f);
                p.Stand(war.Ground(camp.flagAt + Vector3.forward * 1.2f), 0f);
                war.Step(dt);
                p.usePressed = true;
                war.Step(dt);
                foreach (float at in new[] { 0.7f, 1.4f, 2f, 2.5f, 4f, 6f }) { while (war.view != null && war.view.t < at) war.Step(dt); Shoot($"camp-view-{at:0.0}", war.view?.canvas); }
                PassView(war);
                p.Stand(stood, yaw);
                p.pitch = pitch;
                Run(1f);
                Shoot("camp-yours");
            }
            finally { SaveGame.pathOverride = null; Island.Use(0); }
        }
    }
}

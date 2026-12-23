using System.IO;
using System.Linq;
using Spork.Cell;
using Spork.CreatureStage;
using Spork.TribeStage;
using Spork.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Spork.EditorTools
{
    /// The look of the land (see LandLook.cs): its materials, the check on them, and pictures of every kind of place.
    public static partial class SporkBuilder
    {
        /// Makes (or remakes) the materials of the land's sky, water, grass, specks and dust. The scenes point at them, so they
        /// don't need to be built again for a change of look.
        [MenuItem("Spork/Build Land Look")]
        public static void BuildLandLook()
        {
            MakeLandMaterials();
            AssetDatabase.SaveAssets();
            Debug.Log("[Spork] Built the land look");
        }

        static void MakeLandMaterials()
        {
            Material Look(string name, string shader)
            {
                string path = Root + "/Resources/Look/" + name + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(SeaShader(shader)); AssetDatabase.CreateAsset(m, path); }
                m.shader = SeaShader(shader);
                EditorUtility.SetDirty(m);
                return m;
            }
            // (Made anew when it was still the flat, plain water.)
            string water = Root + "/Materials/LandWater.mat";
            var w = AssetDatabase.LoadAssetAtPath<Material>(water);
            if (w == null) { w = new Material(SeaShader("LandWater")); AssetDatabase.CreateAsset(w, water); }
            else if (w.shader != SeaShader("LandWater"))
            {
                var fresh = new Material(SeaShader("LandWater")) { name = w.name };
                EditorUtility.CopySerialized(fresh, w);
                Object.DestroyImmediate(fresh);
                EditorUtility.SetDirty(w);
            }
            Look("LandSky", "LandSky");
            Look("LandPuff", "LandPuff");
            Look("LandFire", "LandFire");
            Look("LandGrass", "LandGrass").SetFloat("_Box", LandLook.Box);
            Look("LandFlower", "LandFlower").SetFloat("_Box", LandLook.Box);
            Look("Craft", "Craft");
            var motes = Look("LandMotes", "SeaDust");
            motes.SetColor("_BaseColor", new Color(1f, 0.97f, 0.88f, 0.5f));
            motes.SetVector("_Box", new Vector4(26f, 12f, 26f, 0f));
            motes.SetVector("_Size", new Vector4(0.008f, 0.03f, 0f, 0f));
            motes.SetFloat("_Drift", 1.4f);
            motes.SetFloat("_Rise", 0.05f);
        }

        /// Check: the land's materials work, its shaders know the right heights, thick grass grows where it should and lies down
        /// under feet, dust comes and goes, the view dips and widens and comes back, and buttons spring back.
        [MenuItem("Spork/Check Land Look")]
        public static void CheckLandLook()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            foreach (var name in new[] { "LandSky", "LandGrass", "LandMotes", "LandPuff", "LandFire" })
            {
                var m = Sea.Look(name);
                Expect($"the {name} look is there and its shader works", m != null && m.shader != null && m.shader.isSupported && !ShaderUtil.ShaderHasError(m.shader));
            }
            foreach (var name in new[] { "LandWater", "LandGround" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + name + ".mat");
                Expect($"{name} uses its own shader, and that works", m.shader.name == "Spork/" + name && !ShaderUtil.ShaderHasError(m.shader));
            }

            var game = OpenCreatureStage();
            var look = game.look;
            float worst = 0f;
            int spots = 0, grassRight = 0;
            // (At the corners of the ground's own grid: between them the ground is straight, and so is what the shaders see.)
            for (float x = -200f; x <= 200f; x += Island.Step * 5f)
                for (float z = -200f; z <= 200f; z += Island.Step * 5f)
                {
                    if (Island.Out(x, z) > 1.05f || Island.Normal(x, z).y < 0.75f) continue;
                    spots++;
                    worst = Mathf.Max(worst, Mathf.Abs(LandLook.BakedHeight(x, z) - Island.Height(x, z)));
                    float grass = LandLook.BakedGrass(x, z);
                    bool dry = Island.Depth(x, z) < -2.6f, wet = Island.Depth(x, z) > 0f;
                    if (dry ? grass > 0.5f : !wet || grass < 0.05f) grassRight++;
                }
            Expect($"the shaders know how high the ground is (at most {worst:0.000} m off)", spots > 300 && worst < 0.01f);
            Expect($"grass grows on dry ground and not in the water ({grassRight} of {spots})", grassRight == spots);
            Expect("the shaders know which way the sun is", Vector3.Dot((Vector3)Shader.GetGlobalVector("_SporkSunTo"), -game.day.sun.transform.forward) > 0.99f);

            // Walking about.
            const float dt = 1f / 60f;
            var p = game.player;
            p.scripted = true;

            game.Step(dt);
            Expect("the grass lies down where the creature stands", Shader.GetGlobalInteger("_SporkTreadCount") >= 2
                && ((Vector2)Shader.GetGlobalVectorArray("_SporkTreads")[0] - new Vector2(p.transform.position.x, p.transform.position.z)).magnitude < 0.5f);
            look.puffs.Clear();
            for (float t = 0f; t < 1f; t += dt) game.Step(dt);
            Expect("standing still makes no dust", look.puffs.Count == 0);
            float width = game.cam.Cam.fieldOfView;
            var start = p.transform.position;
            p.move = Vector2.up;
            p.sprintHeld = true;
            for (float t = 0f; t < 1.5f; t += dt) game.Step(dt);
            Expect("sprinting kicks up dust and widens the view", look.puffs.Count > 2 && game.cam.Cam.fieldOfView > width + 3f);
            p.move = Vector2.zero;
            p.sprintHeld = false;
            // (Back where nobody else walks by and makes dust.)
            p.transform.position = start;
            p.velocity = Vector3.zero;
            for (float t = 0f; t < 2f; t += dt) game.Step(dt);

            Expect("then both go away again", look.puffs.Count == 0 && Mathf.Abs(game.cam.Cam.fieldOfView - width) < 0.1f);
            float still = game.cam.Cam.transform.position.y, lowest = still;
            p.jumpPressed = true;
            int most = 0;
            for (float t = 0f; t < 1.6f; t += dt)
            {
                game.Step(dt);
                if (p.grounded) lowest = Mathf.Min(lowest, game.cam.Cam.transform.position.y);
                most = Mathf.Max(most, look.puffs.Count);
            }
            Expect($"landing from a jump throws up dust and dips the view a little ({still - lowest:0.00} m)", most >= 8 && still - lowest > 0.02f && still - lowest < 1f);
            for (float t = 0f; t < 1.5f; t += dt) game.Step(dt);
            Expect("and it comes back up", Mathf.Abs(game.cam.Cam.transform.position.y - still) < 0.03f);
            for (int i = 0; i < Puffs.Most * 2; i++) look.puffs.Add(p.transform.position, Vector3.up, 1f, 0.1f, 0.2f, Color.white);
            Expect("there are never too many puffs", look.puffs.Count == Puffs.Most);
            look.puffs.Clear();

            // Buttons.
            var canvas = UiKit.MakeCanvas(new GameObject("spring check"), 5);
            var button = UiKit.Btn(canvas.transform, "try", "Try", 20, UiKit.ButtonBg, UiKit.Ink, null);
            var spring = button.GetComponent<Springy>();
            var events = new PointerEventData(EventSystem.current);
            void Wait() { for (int i = 0; i < 60; i++) spring.Step(dt); }
            spring.OnPointerEnter(events); Wait();
            float over = button.transform.localScale.x;
            spring.OnPointerDown(events); Wait();
            float down = button.transform.localScale.x;
            spring.OnPointerUp(events); spring.OnPointerExit(events); Wait();
            Expect("a button grows under the pointer, gives when pressed and springs back", over > 1.03f && down < 0.96f && button.transform.localScale == Vector3.one);
            Object.DestroyImmediate(canvas.gameObject);
            Debug.Log("[Spork] land look check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: in the tribe stage the zoom goes to the pointer, a click leaves rings and dust that go away, a finished
        /// building springs and comes to rest, fires smoke, the grass is gone from high up, and the list of keys folds away.
        [MenuItem("Spork/Check Tribe Feel")]
        public static void CheckTribeFeel()
        {
            CheckTribeLook();
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            const float dt = 1f / 30f;
            var game = OpenTribeStage();
            void Run(float secs) { for (float t = 0f; t < secs; t += dt) game.Step(dt); }
            var view = game.view;
            var look = game.look;
            view.LookAt(game.home.at, 40f);
            view.Snap();
            Run(2f);
            Expect("the campfire smokes and sparks", look.puffs.Count > 3);
            // (The grass goes by the picture of the worn earth now.)
            Expect("nothing tall grows by the fire", Shader.GetGlobalFloat("_SporkWornOn") == 1f && Enumerable.Range(0, 12).All(i => look.WornAt(game.home.at + new Vector3(Mathf.Cos(i * 0.52f), 0f, Mathf.Sin(i * 0.52f)) * 3.5f) > 0.9f));

            // The zoom.
            var spot = game.home.at + new Vector3(8f, 0f, 6f);
            spot.y = Island.Height(spot.x, spot.z);
            var before = view.Cam.WorldToViewportPoint(spot);
            view.Zoom(3f, spot);
            view.Snap();
            var after = view.Cam.WorldToViewportPoint(spot);
            Expect($"zooming in keeps what is under the pointer there (it moved {((Vector2)(after - before)).magnitude:0.00} of the screen)", view.distance < 30f && ((Vector2)(after - before)).magnitude < 0.06f);
            var middle = view.wantFocus;
            view.Zoom(-3f);
            view.Snap();
            Expect("zooming out goes straight back", view.wantFocus == middle && Mathf.Abs(view.distance - 40f) < 0.1f);

            // Picking and sending.
            var m = game.home.members[1];
            game.orders.picked.Add(m);
            game.orders.SendTo(game.home.at + new Vector3(6f, 0f, -6f));
            Expect("a click on the ground marks the spot", game.orders.MarkAt.HasValue);
            Run(1.2f);
            Expect("and the mark goes away", !game.orders.MarkAt.HasValue);
            game.orders.Drop();

            // A building.
            game.home.Put(Good.Wood, 50);
            var b = game.buildings.Place(BuildingKind.Hut, RoomFor(game, BuildingKind.Hut).Value);
            look.puffs.Clear();
            for (float t = 0f; t < 2f; t += 0.1f) game.buildings.Raise(b, 0.1f);
            Expect("dust rises while a hut is built", look.puffs.Count >= 3 && !b.Done);
            look.puffs.Clear();
            game.buildings.Raise(b, 999f);
            game.home.Finished(b);
            int burst = look.puffs.Count;
            float high = 0f;
            for (float t = 0f; t < 0.5f; t += dt) { game.Step(dt); high = Mathf.Max(high, b.model.localScale.y); }
            Run(0.6f);
            Expect($"a finished hut springs up ({high:0.00}) with a burst of dust, and comes to rest", burst >= 20 && high > 1.05f && high < 1.3f && b.model.localScale == Vector3.one);

            // From high up, and the keys.
            view.LookAt(game.home.at, 110f);
            view.Snap();
            game.Step(dt);
            Expect("from high up the thick grass isn't drawn", !look.grass.gameObject.activeSelf);
            var hud = game.hud;
            Expect("the list of keys is folded away at first, and says how to open it", !hud.KeysOpen && hud.keysText.text.Contains("H"));
            hud.ShowKeys(true);
            Run(2f);
            Expect("opened with H it stays open", hud.KeysOpen && hud.keysText.text.Contains("Zoom"));

            // A calm screen: only what is needed now.
            Expect("no signs for tribes that haven't come, and the jobs are folded away", !hud.JobsOpen && Enumerable.Range(0, Spork.Creature.TribeLibrary.PerGame).All(i => hud.strangers.SignShowing(i) == (i < game.strangers.tribes.Count && game.strangers.tribes[i].Standing != Standing.AtSea)));
            Expect("the Tribe button says who has no job", hud.tribeWords.text.Contains("Tribe " + game.home.members.Count) && (game.home.CountOf(Job.None) == 0 || hud.tribeWords.text.Contains("without a job")));
            hud.tribeButton.onClick.Invoke();
            Expect("a click on it opens the jobs, and another folds them away", hud.JobsOpen && hud.jobButton[(Job.Guard, 1)].gameObject.activeInHierarchy);
            hud.tribeButton.onClick.Invoke();
            Expect("(folded away)", !hud.JobsOpen);
            game.home.Pay((Good.Fish, game.home.Count(Good.Fish)));
            bool none = !hud.GoodShowing(Good.Fish);
            game.home.Put(Good.Fish, 3);
            Run(0.4f);
            Expect("goods have a number from when there first are some", none && hud.GoodShowing(Good.Fish) && hud.GoodShowing(Good.Fruit));
            bool early = hud.IdeasShowing;
            RaiseStone(game);
            Run(0.4f);
            Expect("the Ideas button comes with the thinking stone", !early && hud.IdeasShowing);
            Debug.Log("[Spork] tribe feel check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the thinking stone stands in its hut, can be seen in there from the usual view (and from a bit to the side),
        /// somebody who tinkers stands at the way in, and the lamp goes on at night.
        [MenuItem("Spork/Check Thinking Hut")]
        public static void CheckThinkingHut()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenTribeStage();
            void Run(float secs) { for (float t = 0f; t < secs; t += 1f / 30f) game.Step(1f / 30f); }
            RaiseStone(game);
            Run(1.5f);
            var v = game.home;
            var stone = v.stone;
            var hut = v.buildings.First(b => b.kind == BuildingKind.Thinking).model;
            Expect("it has a wall, a roof and dyed reeds in your colour", hut.Find("wall") != null && hut.Find("roof") != null && Same(Tint(hut, "dyed"), v.Colour));

            // Is anything of the hut between the view and what lies on the stone?
            var tris = hut.GetComponentsInChildren<MeshFilter>().SelectMany(f => { var p = f.sharedMesh.vertices; return f.sharedMesh.triangles.Select(i => f.transform.TransformPoint(p[i])); }).ToArray();
            bool Clear(Vector3 from, Vector3 to)
            {
                Vector3 d = to - from;
                for (int i = 0; i < tris.Length; i += 3)
                {
                    Vector3 e = tris[i + 1] - tris[i], f = tris[i + 2] - tris[i], h = Vector3.Cross(d, f);
                    float det = Vector3.Dot(e, h);
                    if (Mathf.Abs(det) < 1e-9f) continue;
                    var s = from - tris[i];
                    var q = Vector3.Cross(s, e);
                    float a = Vector3.Dot(s, h) / det, b = Vector3.Dot(d, q) / det, t = Vector3.Dot(f, q) / det;
                    if (a >= 0f && b >= 0f && a + b <= 1f && t > 0f && t < 0.995f) return false;
                }
                return true;
            }
            foreach (float yaw in new[] { 0f, 25f, -25f })
                foreach (float far in new[] { 14f, 30f })
                {
                    game.view.LookAt(stone.at, far);
                    game.view.wantYaw = yaw;
                    game.view.Snap();
                    var eye = game.view.Cam.transform.position;
                    Expect($"from {far:0} m, turned {yaw:0}, both hollows can be seen", new[] { -0.48f, 0.48f }.All(x => Clear(eye, stone.transform.TransformPoint(new Vector3(x, ThinkingStone.Top + 0.25f, 0f)))));
                }

            game.sites.Spot(stone.site, v.members[1], out var spot);
            Expect("whoever tinkers stands in front of the way in", Vector3.Dot((spot - stone.at).normalized, hut.forward) > 0.7f);
            var life = hut.GetComponent<HutLife>();
            game.day.Noon();
            game.Step(0.02f);
            Expect("the lamp is off by day", !life.lamp.enabled);
            game.day.time = DayCycle.MidnightAt;
            game.Step(0.02f);
            Expect("and on at night", life.lamp.enabled && life.lamp.intensity > 4f && life.DoorNow.r > 1.1f);
            Debug.Log("[Spork] thinking hut check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures of the thinking stone's hut: by day with two things on the stone, turned, from behind, and at night.
        [MenuItem("Spork/Render Thinking Hut")]
        public static void RenderThinkingHut()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var game = OpenTribeStage();
            float shadows = TribeStageGame.SetShadows(TribeStageGame.ShadowDistance);
            game.hud.Canvas.enabled = false;
            RaiseStone(game);
            for (int i = 0; i < 50; i++) game.Step(1f / 30f);
            var stone = game.home.stone;
            stone.Lay(Thing.Wood, Thing.Fire, 0f);
            void Shot(string name, float far, float yaw, float time)
            {
                game.day.time = time;
                game.view.LookAt(stone.at, far);
                game.view.wantYaw = yaw;
                game.view.Snap();
                for (int i = 0; i < 40; i++) game.Step(1f / 30f);
                game.view.LookAt(stone.at, far);
                game.view.Snap();
                Render(game.view.Cam, Path.Combine(outDir, name + ".png"));
            }
            Shot("92-stone-hut", 11f, 0f, 0.05f);
            Shot("92-stone-hut", 11f, 0f, 0.05f);
            Shot("92b-stone-hut-side", 11f, 50f, 0.05f);
            Shot("92c-stone-hut-back", 13f, 180f, 0.05f);
            Shot("92d-stone-hut-night", 11f, 0f, DayCycle.MidnightAt);
            Shot("92e-stone-hut-far", 32f, 0f, 0.05f);
            TribeStageGame.SetShadows(shadows);
            Debug.Log("[Spork] thinking hut previews saved to " + outDir);
        }

        /// Pictures of the land in every kind of place and light, from both stages' views.
        [MenuItem("Spork/Render Land Look")]
        public static void RenderLandLook()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var game = OpenCreatureStage();
            game.hud.Show(false);
            var cam = game.cam;
            var p = game.player;
            p.scripted = true;
            void Shot(string name, Vector3 at, float yaw, float time, float pitch = 14f, float walk = 0f)
            {
                at.y = Island.Height(at.x, at.z);
                p.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw + 40f, 0f));
                p.velocity = Vector3.zero;
                game.day.time = time;
                cam.yaw = yaw;
                cam.pitch = pitch;
                p.move = walk > 0f ? Vector2.up : Vector2.zero;
                p.sprintHeld = walk > 0f;
                cam.Snap();
                for (float t = 0f; t < walk; t += 1f / 60f) game.Step(1f / 60f);
                game.day.time = time;
                game.Step(1f / 60f);
                cam.Snap();
                Render(cam.Cam, Path.Combine(outDir, name + ".png"));
                p.move = Vector2.zero;
            }
            // (The first picture is taken before all the shaders are ready.)
            Shot("90-plains", Vector3.zero, 0f, 0.05f);
            Vector3 Place(string n) => game.island.places.First(x => x.name == n).at;
            var nest = Place("the purple beach");
            Shot("90-plains", nest + new Vector3(14f, 0f, 22f), 20f, 0.05f, 12f, 1.2f);
            Shot("90b-plains-evening", nest + new Vector3(14f, 0f, 22f), -120f, DayCycle.SunsetAt, 8f);
            Shot("90c-forest", Place("the blue forest") + new Vector3(4f, 0f, 3f), 60f, 0.05f, 8f);
            var lake = Place("the lake");
            var shore = lake + new Vector3(0f, 0f, -Island.LakeRadius * 1.12f);
            Shot("90d-lake", shore, 10f, 0.05f, 16f);
            Shot("90e-hills", Place("the orange hills"), 140f, 0.05f, 10f);
            Shot("90f-night", nest + new Vector3(14f, 0f, 22f), -30f, DayCycle.MidnightAt, 2f);
            var coast = new Vector3(Island.NestSpot.x, 0f, Island.NestSpot.y).normalized * (Island.CoastAt(Island.NestSpot.x, Island.NestSpot.y) - 1.5f);
            Shot("90g-beach", coast, 150f, 0.05f, 18f, 0.4f);

            var tribe = OpenTribeStage();
            float shadows = TribeStageGame.SetShadows(TribeStageGame.ShadowDistance);
            UiKit.CaptureWith(tribe.hud.Canvas, tribe.view.Cam);
            void From(string name, Vector3 at, float distance, float time, float yaw = 0f)
            {
                tribe.view.LookAt(at, distance);
                tribe.view.wantYaw = yaw;
                tribe.view.Snap();
                tribe.day.time = time;
                for (int i = 0; i < 90; i++) tribe.Step(1f / 30f);
                Render(tribe.view.Cam, Path.Combine(outDir, name + ".png"));
            }
            tribe.home.Put(Good.Wood, 50);
            var hut = RoomFor(tribe, BuildingKind.Hut).Value;
            tribe.home.Finished(Raised(tribe, hut));
            From("91-village", tribe.home.at, 24f, 0.05f);
            From("91b-village-high", tribe.home.at, 60f, 0.05f, 30f);
            From("91c-village-night", tribe.home.at, 20f, DayCycle.MidnightAt);
            From("91d-lake", new Vector3(Island.LakeSpot.x, 0f, Island.LakeSpot.y - 20f), 45f, 0.05f);
            From("91e-far", tribe.home.at, 110f, 0.05f);
            TribeStageGame.SetShadows(shadows);
            Debug.Log("[Spork] land look previews saved to " + outDir);
        }

        static Building Raised(TribeStageGame game, Vector3 at)
        {
            var b = game.buildings.Place(BuildingKind.Hut, at);
            game.buildings.Raise(b, 999f);
            return b;
        }
    }
}

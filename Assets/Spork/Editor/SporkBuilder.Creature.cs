using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Fish;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The creature stage (on land): its checks and preview pictures.
    public static partial class SporkBuilder
    {
        /// Check: fish become the right land creatures (fins become legs), legs keep their shape through save and load,
        /// the parts give the right stats, and the body stands on its feet and walks.
        [MenuItem("Spork/Check Creature Design")]
        public static void CheckCreatureDesign()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }

            // Every fish part has a land part (fins become legs instead).
            foreach (var fp in FishPartCatalog.All)
            {
                bool fin = fp.id == "sidefins" || fp.id == "tailfin" || fp.id == "burstfin";
                Expect($"fish part {fp.id} has a land part{(fin ? " (legs)" : "")}", fin || CreaturePartCatalog.FromFishPart(fp.id) != null);
            }
            Expect("fin spines become back spikes, the ink sack a stink gland, the back fin a crest",
                CreaturePartCatalog.FromFishPart("spines").id == "backspikes" && CreaturePartCatalog.FromFishPart("inksack").id == "stink" && CreaturePartCatalog.FromFishPart("backfin").id == "crest");
            Expect("every part has a name and a description, and costs DNA (a plain foot is free)",
                CreaturePartCatalog.All.All(p => !string.IsNullOrEmpty(p.name) && !string.IsNullOrEmpty(p.description) && (p.cost > 0 || p.id == "foot_plain")));
            var starters = CreaturePartCatalog.Starters.Select(p => p.id).ToList();
            Expect("the free extras are a claw, a crest, small wings and three noses (plus legs and plain feet)",
                starters.Contains("foot_claw") && starters.Contains("crest") && starters.Contains("wings_small") && starters.Contains("leg") && starters.Contains("foot_plain") && starters.Contains("eye_green") && starters.Contains("arms")
                && starters.Contains("nose_button") && starters.Contains("nose_snuffle") && starters.Contains("nostrils") && starters.Count == 10);

            FishDesign Fish(string mouth, params string[] more)
            {
                var f = FishDesign.Bare();
                f.bodyColor = new Color(0.9f, 0.3f, 0.5f, 1f);
                f.bodyTexture = BodyTexture.Polygon;
                f.Add(mouth, 1f, 0f);
                foreach (var m in more)
                {
                    var def = FishPartCatalog.Get(m);
                    if (def.mount == FishPartDef.Mount.Side) f.AddPair(m, 0.6f, 100f);
                    else f.Add(m, def.mount == FishPartDef.Mount.Tail ? 0f : 0.5f, 0f);
                }
                return f;
            }
            var herb = CreatureDesign.FromFish(Fish("lips"));
            var carn = CreatureDesign.FromFish(Fish("fangs"));
            var omni = CreatureDesign.FromFish(Fish("snout"));
            Expect("grazer lips become a plant-eating beak", CreatureStats.From(herb).diet == Diet.Herbivore && herb.parts.Any(p => p.id == "beak"));
            Expect("a fang jaw becomes a meat-eating maw", CreatureStats.From(carn).diet == Diet.Carnivore && carn.parts.Any(p => p.id == "maw"));
            Expect("a snout stays a snout that eats both", CreatureStats.From(omni).diet == Diet.Omnivore && omni.parts.Any(p => p.id == "snout_land"));
            Expect("colour, skin and spine carry over", herb.bodyColor.r > 0.85f && herb.bodyColor.a == 1f && herb.bodyTexture == BodyTexture.Polygon && herb.sections.Count == FishDesign.StartSections);

            var finless = CreatureDesign.FromFish(Fish("lips"));
            Expect("a fish with no fins still gets a pair of legs", finless.LegPairs == 1 && finless.legs.Count == 2);
            var side = CreatureDesign.FromFish(Fish("lips", "sidefins"));
            Expect("side fins become a pair of legs", side.LegPairs == 1);
            var four = CreatureDesign.FromFish(Fish("lips", "sidefins", "tailfin"));
            Expect("side fins and a tail fin become two pairs of legs", four.LegPairs == 2 && four.legs.Count == 4);
            Expect("the legs are mirrored twins", four.legs.All(l => four.FindLeg(l.pairUid) != null && Mathf.Approximately(four.FindLeg(l.pairUid).around, -l.around)));
            var burst = CreatureDesign.FromFish(Fish("lips", "sidefins", "tailfin", "burstfin"));
            Expect("a burst fin gives the back legs spring feet", burst.LegPairs == 2 && burst.legs.Count(l => l.footId == "foot_spring") == 2);
            var fancy = CreatureDesign.FromFish(Fish("fangs", "sidefins", "backfin", "spines", "inksack", "bulb", "fisheye"));
            Debug.Log("[Spork] fancy fish as a creature: " + string.Join(", ", fancy.parts.Select(p => $"{p.id}@{p.along:0.00}/{p.around:0}")) + $"; {fancy.LegPairs} leg pairs");
            Expect("its back fin, spines, ink sack, bulb and eyes all carry over",
                new[] { "crest", "backspikes", "stink", "bulb_land", "eye_blue" }.All(id => fancy.parts.Any(p => p.id == id)));
            Expect("the eyes stay a mirrored pair", fancy.parts.Where(p => p.id == "eye_blue").Count() == 2 && fancy.parts.First(p => p.id == "eye_blue").pairUid != 0);
            Expect("a fish from the fish stage's own starter turns into a creature",
                CreatureDesign.FromFish(FishDesign.Starter()).parts.Any(p => p.id == "snout_land") && CreatureDesign.FromFish(FishDesign.Starter()).LegPairs == 2);

            // Legs: the limits, shaping and saving.
            var d = CreatureDesign.Starter();
            for (int i = 0; i < 6; i++) d.AddLegs(0.5f);
            Expect("no more than 4 pairs of legs", d.LegPairs == CreatureDesign.MaxLegPairs && d.legs.Count == 8);
            var leg = d.legs[0];
            d.ShapeLeg(leg.uid, new Vector3(0.1f, -0.5f, 0.2f), new Vector3(0.2f, -1.1f, 0f));
            var twin = d.FindLeg(leg.pairUid);
            Expect("shaping a leg shapes its twin too", twin.knee == leg.knee && twin.foot == leg.foot);
            d.ShapeLeg(leg.uid, new Vector3(0f, -5f, 0f), new Vector3(0f, 3f, 0f));
            Expect("a leg can't be dragged too long (a foot may be lifted up)",
                leg.Upper <= CreatureDesign.MaxBone + 1e-3f && leg.Lower <= CreatureDesign.MaxBone + 1e-3f);
            d.SetFoot(leg.uid, "foot_hoof");
            Expect("a foot change goes on both legs of the pair", leg.footId == "foot_hoof" && twin.footId == "foot_hoof");
            var clone = d.Clone();
            Expect("a creature saves and loads with its legs' hip, knee and foot",
                clone.legs.Count == d.legs.Count && clone.legs[0].knee == d.legs[0].knee && clone.legs[0].foot == d.legs[0].foot && clone.legs[0].footId == "foot_hoof" && clone.legs[0].pairUid == d.legs[0].pairUid);
            d.RemoveLegs(leg.uid);
            Expect("removing a leg removes its twin", d.legs.Count == 6);

            // Stats.
            CreatureDesign WithLegs(float down, string foot = "foot_plain")
            {
                var c = CreatureDesign.Bare();
                c.Add("beak", 1f, 0f);
                var r = c.AddLegs(0.7f, 130f, foot);
                c.ShapeLeg(r.uid, new Vector3(0.1f, -down * 0.45f, 0.08f), new Vector3(0.14f, -down, 0f));
                var b2 = c.AddLegs(0.25f, 130f, foot);
                c.ShapeLeg(b2.uid, new Vector3(0.1f, -down * 0.45f, -0.08f), new Vector3(0.14f, -down, 0f));
                return c;
            }
            var mouthOnly = CreatureDesign.Bare(); mouthOnly.Add("beak", 1f, 0f);
            var shortS = CreatureStats.From(WithLegs(0.4f));
            var longS = CreatureStats.From(WithLegs(1f));
            var noLegs = CreatureStats.From(mouthOnly);
            Expect("a creature with only a mouth is allowed: it slithers, slowly", noLegs.Slithers && noLegs.speed > 0f && noLegs.speed < shortS.speed && noLegs.diet == Diet.Herbivore);
            Expect("longer legs run faster and jump higher", longS.speed > shortS.speed && longS.jump > shortS.jump);
            Expect("hooves run faster", CreatureStats.From(WithLegs(0.6f, "foot_hoof")).speed > CreatureStats.From(WithLegs(0.6f)).speed);
            Expect("spring feet jump higher", CreatureStats.From(WithLegs(0.6f, "foot_spring")).jump > CreatureStats.From(WithLegs(0.6f)).jump + 1f);
            Expect("claw feet give a claw attack", CreatureStats.From(WithLegs(0.6f, "foot_claw")).claw > 0f && shortS.claw == 0f);
            CreatureStats With(params string[] ids)
            {
                var c = WithLegs(0.6f);
                foreach (var id in ids)
                {
                    var def = CreaturePartCatalog.Get(id);
                    if (def.mount == CreaturePartDef.Mount.Side) c.AddPair(id, 0.6f, 90f);
                    else c.Add(id, 0.6f, 0f);
                }
                return CreatureStats.From(c);
            }
            var plain = With();
            Expect("wings glide (no wings, no glide), big wings farther and with a flap",
                plain.glide == 0f && With("wings_small").glide > 0f && With("wings_big").glide > With("wings_small").glide && With("wings_big").flap > 0f && With("wings_small").flap == 0f);
            Expect("the throat sac is gone (singing comes with mouths)", CreaturePartCatalog.Get("throatsac") == null);
            Expect("the singing mouths sing (a plain mouth doesn't sing as well)", With("beak_song").sing > With("beak").sing && With("maw_howl").sing > With("maw").sing && With("snout_croon").sing > plain.sing);
            Expect("green, reptile and stalk eyes all see", With("eye_green").sight > 0f && With("eye_reptile").sight > 0f && With("eye_stalk").sight > 0f);
            Expect("arms let it grab (no arms, no grabbing)", With("arms").grab && !plain.grab);
            Expect("a crest and a frill pose better", With("crest").pose > plain.pose && With("frill").pose > plain.pose);
            Expect("a tail plume dances better", With("plume").dance > plain.dance);
            Expect("long legs dance a bit better", longS.dance > shortS.dance);
            Expect("horn, tail club and spikes give charge, club and spikes", With("horn").charge > 0f && With("tailclub").club > 0f && With("backspikes").spikes > 0f);
            Expect("a stink gland gives a stink cloud", With("stink").stink > 0f && plain.stink == 0f);
            Expect("a mirrored pair counts once", With("frill").pose == With("frill", "frill").pose);
            Expect("the glow bulb adds nothing", With("bulb_land").Equals(plain));

            // The body: it stands on its feet, the parts sit on the skin, and walking moves the feet.
            UseCellMaterials();
            var go = new GameObject("creature probe");
            var body = go.AddComponent<CreatureBody>();
            foreach (BodyTexture skin in System.Enum.GetValues(typeof(BodyTexture)))
            {
                var f = fancy.Clone();
                f.bodyTexture = skin;
                body.Build(f);
                float lowest = float.MaxValue;
                foreach (var l in f.legs) lowest = Mathf.Min(lowest, body.FootWorld(l.uid).y);
                Expect($"{skin} skin: it stands with its feet on the ground", Mathf.Abs(lowest) < 0.02f && body.Lift > 0.2f);
            }
            body.Build(fancy);
            foreach (var p in fancy.parts)
            {
                var model = body.PartModel(p.uid);
                var def = CreaturePartCatalog.Get(p.id);
                bool onSkin = model != null;
                if (onSkin && (def.mount == CreaturePartDef.Mount.Side || def.mount == CreaturePartDef.Mount.Top))
                    onSkin = (model.localPosition - body.Skin.SurfacePoint(p.along, p.around, out _)).magnitude < 0.25f;
                Expect($"part {p.id} is on the body", onSkin);
            }
            foreach (var l in fancy.legs)
            {
                var (hip, knee, foot) = body.LegJoints(l.uid);
                Expect($"leg {l.uid}: hip on the body, knee and foot below it, bones the right length",
                    hip.y > foot.y + 0.2f && Mathf.Abs((knee - hip).magnitude - l.Upper * body.transform.lossyScale.y) < 0.03f && Mathf.Abs((foot - knee).magnitude - l.Lower) < 0.06f
                    && (l.Left ? hip.x < 0f : hip.x > 0f));
            }
            var front = fancy.legs.First(l => !l.Left);
            var z0 = body.FootWorld(front.uid).z;
            float minY = float.MaxValue, maxY = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            body.walk = 1f;
            for (int i = 0; i < 40; i++)
            {
                body.Tick(0.05f, 3f);
                body.Animate(i * 0.05f);
                var fw = body.FootWorld(front.uid);
                minY = Mathf.Min(minY, fw.y); maxY = Mathf.Max(maxY, fw.y);
                minZ = Mathf.Min(minZ, fw.z); maxZ = Mathf.Max(maxZ, fw.z);
            }
            Expect("walking swings each foot forward and back and lifts it", maxZ - minZ > body.StepLength * 0.8f && maxY > CreatureBody.StepHeight * 0.6f && minY > -0.02f);
            Expect("walking counts footsteps", body.steps > 2);
            var right = body.FootWorld(front.uid);
            var leftLeg = fancy.legs.First(l => l.uid == front.pairUid);
            body.stride = 0f; body.Tick(0f, 0f); body.Animate(0f);
            Expect("the left and right feet step in turn", Mathf.Abs(body.FootWorld(front.uid).z - body.FootWorld(leftLeg.uid).z) > body.StepLength * 0.5f);
            body.walk = 0f; body.Animate(0f);
            Expect("standing still puts the feet back", Mathf.Abs(body.FootWorld(front.uid).z - z0) < 0.01f);
            body.airborne = true; body.Animate(0f);
            Expect("in the air the feet tuck up", body.FootWorld(front.uid).y > 0.05f);
            body.airborne = false;

            var slither = CreatureDesign.Bare(); slither.Add("maw", 1f, 0f);
            body.Build(slither);
            Expect("with no legs it lies on its belly", body.Slithers && body.Lift > 0.1f && body.Lift < body.Skin.MaxHeight);
            var bodyMesh = body.Skin.GetComponentInChildren<MeshFilter>().sharedMesh;
            float x0 = bodyMesh.vertices.Max(v => v.x);
            body.walk = 1f;
            for (int i = 0; i < 10; i++) { body.Tick(0.05f, 1f); body.Animate(i * 0.05f); }
            Expect("and slithers like an eel when it moves", Mathf.Abs(bodyMesh.vertices.Max(v => v.x) - x0) > 0.01f);

            // The knee solver itself.
            var kn = CreatureBody.SolveKnee(Vector3.zero, new Vector3(0f, -0.8f, 0f), 0.5f, 0.5f, new Vector3(0f, -0.4f, 0.3f));
            Expect("the knee bends toward its hint and keeps both bones' lengths", kn.z > 0.1f && Mathf.Abs(kn.magnitude - 0.5f) < 1e-3f && Mathf.Abs((new Vector3(0f, -0.8f, 0f) - kn).magnitude - 0.5f) < 1e-3f);
            Object.DestroyImmediate(go);
            Debug.Log("[Spork] creature design check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Pictures of land creatures standing in an empty studio (before the creature stage scene exists).
        [MenuItem("Spork/Render Creature Previews")]
        public static void RenderCreatureStudio()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            ReleaseUiInput();
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            UseCellMaterials();
            var cam = Camera.main;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.78f, 0.9f);
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
            var sun = Object.FindAnyObjectByType<Light>();
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 3f;
            ground.GetComponent<Renderer>().sharedMaterial = CellAssets.part;
            CellAssets.Tint(ground.GetComponent<Renderer>(), new Color(0.55f, 0.42f, 0.7f));

            var fish = FishDesign.Starter();
            fish.bodyColor = new Color(0.95f, 0.55f, 0.3f);
            fish.AddPair("burstfin", 0.3f, 120f);
            fish.Add("backfin", 0.5f, 0f);
            var designs = new List<(CreatureDesign d, string file, float walk)>
            {
                (CreatureDesign.FromFish(fish), "60-creature-from-fish.png", 0f),
                (CreatureDesign.FromFish(fish), "60b-creature-walking.png", 1f),
            };
            // One with the free extras and some found parts on.
            var fancy = CreatureDesign.Starter();
            fancy.bodyColor = new Color(0.35f, 0.6f, 0.9f);
            fancy.parts.RemoveAll(p => p.id == "snout_land");
            fancy.Add("maw", 1f, 0f);
            fancy.Add("crest", 0.85f, 0f);
            fancy.Add("horn", 0.95f, 0f);
            fancy.Add("plume", 0f, 0f);
            fancy.AddPair("wings_small", 0.6f, 75f);
            fancy.AddPair("arms", 0.78f, 100f);
            fancy.AddPair("eye_stalk", 0.9f, 25f);
            foreach (var l in fancy.legs.Where(l => !l.Left).ToList()) fancy.SetFoot(l.uid, "foot_claw");
            designs.Add((fancy, "60c-creature-parts.png", 0f));
            // Long legs, three pairs, hooves.
            var tall = CreatureDesign.Bare();
            tall.SetShape(FishShape.Eel);
            tall.bodyColor = new Color(0.85f, 0.75f, 0.3f);
            tall.bodyTexture = BodyTexture.Smooth;
            tall.Add("beak", 1f, 0f);
            tall.AddPair("eye_brown", 0.86f, 58f);
            tall.AddPair("frill", 0.8f, 85f);
            tall.Add("tailclub", 0f, 0f);
            foreach (var at in new[] { 0.75f, 0.5f, 0.25f })
            {
                var r = tall.AddLegs(at, 135f, "foot_hoof");
                tall.ShapeLeg(r.uid, new Vector3(0.14f, -0.45f, -0.14f), new Vector3(0.2f, -0.95f, 0f));
            }
            designs.Add((tall, "60d-creature-long-legs.png", 0.7f));
            var snake = CreatureDesign.Bare();
            snake.SetShape(FishShape.Eel);
            snake.bodyColor = new Color(0.4f, 0.75f, 0.35f);
            snake.Add("maw", 1f, 0f);
            snake.AddPair("eye_blue", 0.86f, 58f);
            snake.Add("backspikes", 0.5f, 0f);
            designs.Add((snake, "60e-creature-no-legs.png", 1f));
            var big = CreatureDesign.FromFish(fish);
            big.AddPair("wings_big", 0.55f, 70f);
            big.Add("bulb_land", 0.9f, 0f);
            big.AddPair("stink", 0.4f, 110f);
            designs.Add((big, "60f-creature-big-wings.png", 0f));

            var go = new GameObject("creature");
            var body = go.AddComponent<CreatureBody>();
            foreach (var (d, file, walk) in designs)
            {
                body.Build(d);
                body.walk = walk;
                body.stride = 0f;
                for (int i = 0; i < 8; i++) body.Tick(0.05f, 3f);
                body.Animate(1.3f);
                go.transform.rotation = Quaternion.Euler(0f, -60f, 0f);
                float h = body.Height;
                cam.transform.position = new Vector3(0f, h * 0.8f + 0.5f, -3.3f);
                cam.transform.LookAt(new Vector3(0f, h * 0.45f, 0f));
                Render(cam, Path.Combine(outDir, file));
            }
            Debug.Log("[Spork] Creature previews saved to " + outDir);
        }

        /// Pictures of every wild species side by side in the studio (62x-wild-*.png), and one close up.
        public static void RenderWildLineup()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            ReleaseUiInput();
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            UseCellMaterials();
            var cam = Camera.main;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.78f, 0.9f);
            cam.fieldOfView = 30f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
            Object.FindAnyObjectByType<Light>().transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 5f;
            ground.GetComponent<Renderer>().sharedMaterial = CellAssets.part;
            CellAssets.Tint(ground.GetComponent<Renderer>(), new Color(0.6f, 0.72f, 0.5f));
            SpeciesLibrary.Load();
            var all = SpeciesLibrary.All;
            for (int page = 0; page * 6 < all.Count; page++)
            {
                var made = new List<GameObject>();
                for (int k = 0; k < 6 && page * 6 + k < all.Count; k++)
                {
                    var go = new GameObject("wild");
                    var body = go.AddComponent<CreatureBody>();
                    body.Build(all[page * 6 + k].design);
                    body.Animate(1.3f);
                    float fit = 1.5f / Mathf.Max(1.5f, Mathf.Max(body.Length * 0.8f, body.Height));
                    go.transform.localScale = Vector3.one * fit;
                    go.transform.SetPositionAndRotation(new Vector3((k % 3 - 1) * 2.5f, 0f, k < 3 ? 2.6f : 0f), Quaternion.Euler(0f, 140f, 0f));
                    made.Add(go);
                }
                cam.transform.position = new Vector3(0f, 4.2f, -9.5f);
                cam.transform.LookAt(new Vector3(0f, 0.75f, 1f));
                if (page == 0) Render(cam, Path.Combine(outDir, "62-wild-0.png"));
                Render(cam, Path.Combine(outDir, "62-wild-" + page + ".png"));
                foreach (var go in made) Object.DestroyImmediate(go);
            }
            Debug.Log("[Spork] Wild line-up saved to " + outDir);
        }

        const string CreatureScenePath = Root + "/Scenes/CreatureStage.unity";

        /// Builds the creature stage's scene: a camera, the sun, post-processing and the stage's runner (which builds the
        /// island in code when it starts). Fourth in the build, after the fish stage.
        [MenuItem("Spork/Build Creature Stage")]
        public static void BuildCreatureStage()
        {
            MakeLandMaterials();
            var water = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/LandWater.mat");
            var groundMat = Mat("LandGround", AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/LandGround.shader"), m => m.SetColor("_BaseColor", Color.white));
            var skinMat = Mat("CreatureSkin", AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/CreatureSkin.shader"), m => { });
            Material M(string n) => AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + n + ".mat");
            var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(Root + "/Settings/CellStagePost.asset");

            ReleaseUiInput();
            var icons = RenderCreaturePartIcons();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 55f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 400f;
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;

            var lightGo = new GameObject("Sun");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.86f);
            light.intensity = 1.35f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.6f;
            lightGo.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            if (profile != null)
            {
                var vol = new GameObject("Post processing").AddComponent<UnityEngine.Rendering.Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
            }
            var game = new GameObject("Creature stage").AddComponent<Spork.CreatureStage.CreatureStageGame>();
            game.partMaterial = M("CellPart");
            game.glowMaterial = M("Glow");
            game.skinMaterial = skinMat;
            game.meatMaterial = M("Meat");
            game.waterMaterial = water;
            game.groundMaterial = groundMat;
            game.partIcons = icons;
            Spork.CreatureStage.CreatureStageGame.Atmosphere(cam);
            EditorSceneManager.SaveScene(scene, CreatureScenePath);
            UseBuildOrder();
            AssetDatabase.SaveAssets();
            Debug.Log("[Spork] Built " + CreatureScenePath);
        }

        const string LandPartsDir = Root + "/Art/Land/Parts";

        /// Pictures of each creature part for the editor's list (Art/Land/Parts/id.png), made from the real part models.
        static Texture2D[] RenderCreaturePartIcons()
        {
            Directory.CreateDirectory(LandPartsDir);
            UseCellMaterials();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.fog = false;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.5f, 0.58f, 0.62f);
            var key = new GameObject("key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.05f;
            key.color = new Color(1f, 0.97f, 0.9f);
            key.transform.rotation = Quaternion.Euler(38f, -140f, 0f);
            var rim = new GameObject("rim").AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.intensity = 0.4f;
            rim.color = new Color(0.6f, 0.85f, 1f);
            rim.transform.rotation = Quaternion.Euler(20f, 60f, 0f);
            var cam = new GameObject("icon camera").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Spork.UI.CreatorLook.Tile;
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 50f;
            var data = cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            foreach (var def in CreaturePartCatalog.All)
            {
                GameObject root;
                if (def.group == CreaturePartGroup.Feet) root = CreaturePartFactory.Foot(def.id, null, null, 1.6f);
                else if (def.id == "leg")
                {
                    root = CreaturePartFactory.LegModel(null, null);
                }
                else root = CreaturePartFactory.Build(def, null);
                var view = def.mount == CreaturePartDef.Mount.Tip || def.mount == CreaturePartDef.Mount.Tail
                    ? new Vector3(0.7f, 0.5f, 0.95f).normalized : new Vector3(0.95f, 0.45f, 0.35f).normalized;
                if (def.group == CreaturePartGroup.Eyes && root.TryGetComponent<CreatureEye>(out var eye))
                {
                    // Eyes look (nearly) straight out of the picture, wide open.
                    eye.phase = 1f;
                    eye.Animate(0f, eye.frame.TransformDirection(new Vector3(-0.5f, 0.25f, 1f)));
                    for (int k = 0; k < 20; k++) eye.Animate(0f, eye.frame.TransformDirection(new Vector3(-0.5f, 0.25f, 1f)));
                    view = def.id == "eye_stalk" ? (eye.frame.forward + eye.frame.right * 0.9f).normalized : (eye.frame.forward + eye.frame.right * -0.35f + eye.frame.up * 0.2f).normalized;
                    cam.transform.rotation = Quaternion.LookRotation(-view, eye.frame.up);
                }
                // Flat parts are seen from the side that shows their shape.
                if (def.group == CreaturePartGroup.Wings || def.id == "frill")
                {
                    var j = root.transform.GetChild(0);
                    view = (j.right + j.up * 0.15f + j.forward * 0.25f).normalized;
                }
                // Noses are seen from the front.
                if (def.id.StartsWith("nos")) view = new Vector3(0.45f, 0.4f, 0.8f).normalized;
                if (def.id == "plume") view = new Vector3(0.95f, 0.25f, 0.35f).normalized;
                var renderers = root.GetComponentsInChildren<Renderer>();
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                float dist = bounds.extents.magnitude / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * (def.group == CreaturePartGroup.Eyes ? 0.58f : 0.72f);
                cam.transform.position = bounds.center + view * dist;
                cam.transform.LookAt(bounds.center, def.group == CreaturePartGroup.Eyes ? cam.transform.up : Vector3.up);
                Render(cam, Path.GetFullPath(LandPartsDir + "/" + def.id + ".png"), 256, 256);
                Object.DestroyImmediate(root);
            }
            AssetDatabase.Refresh();
            var list = new List<Texture2D>();
            foreach (var def in CreaturePartCatalog.All)
            {
                string path = LandPartsDir + "/" + def.id + ".png";
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.sRGBTexture = true;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
                list.Add(AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            }
            return list.ToArray();
        }

        /// Check: the creature editor puts parts on (mirrored), takes them off with DNA back, keeps locked parts off, adds
        /// legs up to 4 pairs, and its hip, knee and foot handles reshape the legs (the twin copies, the body stands on
        /// the new feet, longer legs are faster); feet go on a leg; no mouth, no walking; Walk! hands the creature back.
        [MenuItem("Spork/Check Creature Editor")]
        public static void CheckCreatureEditor()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenCreatureStage();
            var ed = game.editor;
            var cam = game.cam.Cam;
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);

            game.dna = 60;
            game.OpenEditor();
            Expect("the editor opens on the creature, with the screen hidden behind it", ed.IsOpen && game.mode == CreatureStageGame.Mode.Editing && !game.hud.Canvas.enabled
                && ed.budget == 60 && ed.working.legs.Count == 4);
            for (int i = 0; i < 40; i++) { game.creatorMusic.Step(0.05f); game.music.Step(0.05f); }
            Expect("the creature creator plays the cell creator's music, and the island's is quiet", game.creatorMusic.clip.name.Contains("Curious") && game.creatorMusic.level == 1f
                && game.creatorMusic.source.volume > 0f && game.music.source.volume == 0f);
            Expect("every part has a picture", CreaturePartCatalog.All.All(d => game.Icon(d.id) != null));
            var horn = CreaturePartCatalog.Get("horn");
            Expect("a locked part can't be picked up or put on", !game.unlocked.Contains("horn") && !ed.PlacePart(horn, 0.8f, 0f) && !ed.Holding && ed.budget == 60);
            ed.Pick(horn, true);
            Expect("trying says it hasn't been found yet", !ed.Holding && ed.InfoText.Contains("found"));

            // Parts.
            var wings = CreaturePartCatalog.Get("wings_small");
            int parts0 = ed.working.parts.Count;
            Expect("small wings (a free extra) go on as a mirrored pair, costing one part's DNA", ed.PlacePart(wings, 0.5f, 60f)
                && ed.working.parts.Count == parts0 + 2 && ed.budget == 60 - wings.cost);
            var wing = ed.working.parts.First(p => p.id == "wings_small");
            ed.RemovePart(wing);
            Expect("taking them off gives the DNA back", ed.working.parts.Count == parts0 && ed.budget == 60);
            var crest = CreaturePartCatalog.Get("crest");
            ed.PlacePart(crest, 0.7f, 40f);
            Expect("every part goes where it's dropped: a crest on the side is a mirrored pair, right there",
                ed.working.parts.Count(p => p.id == "crest") == 2 && ed.working.parts.Any(p => p.id == "crest" && Mathf.Abs(p.around - 40f) < 0.01f));
            ed.RemovePart(ed.working.parts.First(p => p.id == "crest"));
            ed.PlacePart(crest, 0.7f, 12f);
            var placed = ed.working.parts.First(p => p.id == "crest");
            Expect("dropped close to the middle line it snaps onto it, and it's just one", ed.working.parts.Count(p => p.id == "crest") == 1 && placed.around == 0f);
            int budgetEyes = ed.budget;
            var green = CreaturePartCatalog.Get("eye_green");
            Expect("eyes go anywhere: low on the side near the tail", ed.PlacePart(green, 0.1f, 150f)
                && ed.working.parts.Any(p => p.id == "eye_green" && Mathf.Abs(p.along - 0.1f) < 0.01f && Mathf.Abs(p.around - 150f) < 0.01f));
            var eyeOnBelly = ed.working.parts.First(p => p.id == "eye_green");
            var (eyePos, _) = ed.body.Mount(eyeOnBelly);
            var eyeSkin = ed.body.Surface(0.1f, 150f, out var eyeN);
            Expect("and it sits on the skin there (skin just inside it, air just outside)", ed.body.Inside(eyePos + eyeN * 0.04f) > 0f && ed.body.Inside(eyePos - eyeN * 0.04f) < 0f && Vector3.Distance(eyePos, eyeSkin) < 0.05f);
            ed.RemovePart(eyeOnBelly);
            Expect("reptile eyes are locked until found; stalk eyes can be used", !ed.PlacePart(CreaturePartCatalog.Get("eye_reptile"), 0.85f, 50f)
                && !CreaturePartCatalog.Get("eye_stalk").devOnly && ed.budget == budgetEyes);

            // A part over the spine can be taken off again: it comes before the dots.
            {
                float yaw0 = ed.yaw, pitch0 = ed.pitch;
                int before0 = ed.working.parts.Count;
                bool wins = true, free = false;
                for (int i = 1; i < ed.working.sections.Count - 1; i++)
                {
                    ed.yaw = 90f; ed.pitch = 5f; ed.PlaceCamera();
                    var dot = ed.HandleScreen(i);
                    var bare = ed.DotOrPart(dot);
                    if (bare.handle != i) continue;
                    free = true;
                    // On the side facing the camera, right where the dot is.
                    ed.HitBody(cam.ScreenPointToRay(dot), out float da, out float dr);
                    if (!ed.PlacePart(CreaturePartCatalog.Get("eye_green"), da, dr)) continue;
                    var over = ed.DotOrPart(dot);
                    wins &= over.handle < 0 && over.part != null && over.part.id == "eye_green";
                    ed.RemovePart(ed.working.parts.Last(q => q.id == "eye_green"));
                    wins &= ed.DotOrPart(dot).handle == i;
                }
                Expect("a part over the spine is picked before the spine's dot, and the dot is back once it's off", free && wins && ed.working.parts.Count == before0);
                ed.yaw = yaw0; ed.pitch = pitch0; ed.PlaceCamera();
            }

            // Folders.
            var shown = new HashSet<string>();
            bool tidy = true;
            for (int f = 0; f < Spork.UI.CreatureEditor.Folders.Length; f++)
            {
                ed.OpenFolder(f);
                var list = ed.ShownParts();
                tidy &= list.Count > 0 && list.Count <= Spork.UI.CreatureEditor.FolderRoom && list.All(id => Spork.UI.CreatureEditor.FolderOf(CreaturePartCatalog.Get(id)) == f);
                foreach (var id in list) shown.Add(id);
            }
            Expect("the parts are in folders, each showing only its own kind of part", tidy);
            Expect("every part is in a folder", CreaturePartCatalog.All.Where(d => !d.devOnly).All(d => shown.Contains(d.id)));
            ed.OpenFolder(2);
            var noses = new[] { "nose_button", "nose_snuffle", "nostrils" };
            Expect("noses are parts of their own, in the More folder, free to use from the start", noses.All(id => game.unlocked.Contains(id)
                && Spork.UI.CreatureEditor.Folders[Spork.UI.CreatureEditor.FolderOf(CreaturePartCatalog.Get(id))].name == "More"));
            Expect("feet are in the Legs folder with the leg", ed.ShownParts().Contains("leg") && ed.ShownParts().Contains("foot_claw"));
            var (roomBottom, panelHeight) = ed.FolderFit();
            Expect($"a full folder ({Spork.UI.CreatureEditor.FolderRoom} parts) fits on the screen ({roomBottom:0} of {panelHeight:0})", roomBottom <= panelHeight);
            Expect("there's room for more parts in every folder", Spork.UI.CreatureEditor.Folders.Select((_, i) => CreaturePartCatalog.All.Count(d => Spork.UI.CreatureEditor.FolderOf(d) == i)).Max() <= 18);
            ed.OpenFolder(0);

            // A part dragged out sticks to the cursor.
            ed.yaw = 140f; ed.pitch = 14f; ed.PlaceCamera();
            ed.Pick(CreaturePartCatalog.Get("eye_stalk"), true);
            var awayRay = cam.ScreenPointToRay(new Vector2(cam.pixelWidth * 0.5f, cam.pixelHeight * 0.92f));
            ed.MoveGhost(awayRay, false, 0f, 0f, null);
            var g = ed.GhostModel;
            Expect("a part being dragged hangs on the cursor", g != null && g.gameObject.activeSelf
                && Vector3.Cross(awayRay.direction, g.position - awayRay.origin).magnitude < 0.01f);
            var bodyRay = cam.ScreenPointToRay(cam.WorldToScreenPoint(ed.body.Torso.position + Vector3.up * 0.05f));
            bool hitsBody = ed.HitBody(bodyRay, out float ga, out float gr);
            ed.MoveGhost(bodyRay, hitsBody, ga, gr, null);
            var (gp, _) = ed.body.Mount(new CreaturePart { id = "eye_stalk", along = ga, around = gr });
            Expect("over the body it snaps onto the skin where the cursor is", hitsBody && Vector3.Distance(g.position, ed.body.Torso.TransformPoint(gp)) < 0.01f);
            ed.LetGo(hitsBody, ga, gr, null);
            Expect("letting go there puts it on (two stalk eyes)", !ed.Holding && ed.working.parts.Count(p => p.id == "eye_stalk") == 2);
            ed.RemovePart(ed.working.parts.First(p => p.id == "eye_stalk"));

            // Arms.
            var arms = CreaturePartCatalog.Get("arms");
            Expect("arms (a free extra) go on as a pair and let it grab", ed.PlacePart(arms, 0.78f, 100f) && ed.working.parts.Count(p => p.id == "arms") == 2
                && CreatureStats.From(ed.working).grab && ed.body.PartModel(ed.working.parts.First(p => p.id == "arms").uid) != null);
            var hand0 = ed.body.HandPoint;
            ed.body.armReach = 1f; ed.body.Animate(0f);
            Expect("the arms reach up (to pick fruit)", ed.body.HandPoint.y > hand0.y + 0.15f);
            ed.body.armReach = 0f; ed.body.Animate(0f);
            ed.RemovePart(ed.working.parts.First(p => p.id == "arms"));

            var maw = CreaturePartCatalog.Get("maw");
            ed.PlacePart(maw, 1f, 0f);
            Expect("a new mouth replaces the old one (its DNA back)", ed.working.parts.Count(p => CreaturePartCatalog.Get(p.id).group == CreaturePartGroup.Mouth) == 1
                && ed.working.parts.Any(p => p.id == "maw") && ed.budget == 60 - crest.cost - maw.cost + CreaturePartCatalog.Get("snout_land").cost);

            // Legs: a third pair, then the limit.
            ed.budget = 200;
            Expect("a leg dropped on the side adds a pair", ed.AddLegs(0.5f, 100f) && ed.working.LegPairs == 3 && ed.body.LegCount == 6 && ed.budget == 190);
            ed.AddLegs(0.4f, 120f);
            Expect("no more than 4 pairs", !ed.AddLegs(0.35f, 120f) && ed.working.LegPairs == 4 && ed.InfoText.Contains("4 pairs"));
            var extra = ed.working.legs.Last(l => !l.Left);
            ed.RemoveLegs(extra);
            Expect("removing a pair takes both legs off and gives the DNA back", ed.working.LegPairs == 3 && ed.budget == 190);

            // The handles.
            ed.yaw = 90f; ed.pitch = 5f; ed.PlaceCamera();
            ed.Refresh();
            var front = ed.working.legs.Where(l => !l.Left).OrderByDescending(l => l.along).First();
            var twin = ed.working.FindLeg(front.pairUid);
            for (int j = 0; j < 3; j++)
            {
                var at = ed.LegHandleAt(ed.LegHandleScreen(front.uid, j));
                Expect("the leg's " + new[] { "hip", "knee", "foot" }[j] + " handle is found under the cursor", at.uid == front.uid && at.joint == j);
            }
            bool FeetDown() => ed.working.legs.Where(l => l.planted).All(l => Mathf.Abs(ed.body.LegJoints(l.uid).foot.y - Spork.UI.CreatureEditor.StagePos.y) < 0.03f);
            Expect("every foot starts on the ground", ed.working.legs.All(l => l.planted) && FeetDown());
            float speed0 = CreatureStats.From(ed.working).speed;
            float lift0 = ed.body.Lift;
            ed.Raise(0.3f);
            Expect($"dragging the body up raises it ({lift0:0.00} to {ed.body.Lift:0.00})", ed.body.Lift > lift0 + 0.25f);
            Expect("and the feet stay on the ground (the legs get longer)", FeetDown() && twin.foot == front.foot);
            Expect("longer legs run faster", CreatureStats.From(ed.working).speed > speed0);
            ed.Raise(5f);
            var (liftMin, liftMax) = ed.body.LiftRange();
            Expect("it can't go higher than the legs reach", ed.body.Lift <= liftMax + 0.001f && FeetDown() && front.Lower <= CreatureDesign.MaxBone + 0.001f);
            ed.Raise(-5f);
            Expect("or lower than its belly on the ground", ed.body.Lift >= liftMin - 0.001f && FeetDown());
            ed.Raise(lift0 + 0.3f - ed.body.Lift);
            var foot0 = front.foot;
            ed.MoveJoint(front.uid, 2, new Vector3(0f, -0.3f, 0f));
            Expect("a foot on the ground can't be pushed through it", front.planted && Mathf.Abs(front.foot.y - foot0.y) < 0.01f && FeetDown());
            ed.MoveJoint(front.uid, 2, new Vector3(0f, 0.3f, 0f));
            Expect("dragging a foot up lifts it off the ground (its twin too)", !front.planted && !twin.planted
                && ed.body.LegJoints(front.uid).foot.y > Spork.UI.CreatureEditor.StagePos.y + 0.2f);
            float liftHeld = ed.body.Lift;
            ed.Raise(0.1f);
            Expect("a lifted foot stays up when the body moves", ed.body.LegJoints(front.uid).foot.y > Spork.UI.CreatureEditor.StagePos.y + 0.2f && FeetDown() && ed.body.Lift > liftHeld);
            ed.MoveJoint(front.uid, 2, new Vector3(0f, -1f, 0f));
            Expect("dragging it back down puts it on the ground again", front.planted && FeetDown());
            var knee0 = front.knee;
            ed.MoveJoint(front.uid, 1, new Vector3(0f, 0f, 0.2f));
            var (hipW, kneeW, footW) = ed.body.LegJoints(front.uid);
            Expect("dragging the knee bends the leg there", front.knee.z > knee0.z + 0.15f && Vector3.Distance(kneeW, ed.body.Torso.TransformPoint(ed.body.Torso.InverseTransformPoint(hipW) + front.knee)) < 0.03f);
            float along0 = front.along;
            ed.MoveHip(front.uid, along0 - 0.2f, 120f);
            Expect("dragging the hip moves the pair along the body", Mathf.Abs(front.along - (along0 - 0.2f)) < 0.001f && twin.along == front.along && twin.around == -front.around);
            ed.MoveHip(front.uid, 0.5f, 10f);
            Expect("hips stay low on the sides or under the belly", Mathf.Abs(front.around) >= Spork.UI.CreatureEditor.LegHighest);

            // Dragging the foot handle with the mouse (in a flat plane facing the camera).
            ed.BeginLegDrag(new Spork.UI.CreatureEditor.LegHandle { uid = front.uid, joint = 2 });
            float y0 = front.foot.y;
            var legW = ed.LegJointWorld(new Spork.UI.CreatureEditor.LegHandle { uid = front.uid, joint = 2 });
            Expect("the foot handle sits on the foot of the leg facing the camera", Vector3.Distance(legW, ed.body.LegJoints(ed.VisibleLeg(front.uid).uid).foot) < 0.001f);

            // Feet.
            var claw = CreaturePartCatalog.Get("foot_claw");
            int before = ed.budget;
            Expect("a claw foot (free extra) goes on a pair of legs", ed.PutFoot(front.uid, "foot_claw") && front.footId == "foot_claw" && twin.footId == "foot_claw" && ed.budget == before - claw.cost);
            Expect("claw feet give a claw attack", CreatureStats.From(ed.working).claw > 0f);
            Expect("a locked foot can't go on", !ed.PutFoot(front.uid, "foot_hoof") && front.footId == "foot_claw");
            ed.MoveHip(front.uid, 0.9f, 120f); // clear of the other pairs
            var held = ed.LegUnder(cam.ScreenPointToRay(cam.WorldToScreenPoint(Vector3.Lerp(ed.body.LegJoints(front.uid).knee, ed.body.LegJoints(front.uid).foot, 0.5f))));
            Expect("pointing at a leg finds it", held != null && (held.uid == front.uid || held.uid == twin.uid));

            // The spine.
            ed.yaw = 90f; ed.pitch = 10f; ed.PlaceCamera();
            int mid = ed.working.sections.Count / 2;
            ed.HoverAt(new Vector2(-5000f, -5000f));
            Expect("the spine dots are hidden when the cursor is away", Enumerable.Range(0, ed.working.sections.Count).All(i => !ed.DotShowing(i)));
            ed.HoverAt(ed.HandleScreen(mid));
            Expect("a dot shows when the cursor comes near it", ed.DotShowing(mid) && ed.HandleAt(ed.HandleScreen(mid)) == mid);
            var dotW = ed.DotWorld(mid);
            Expect("the dots sit in the body's skin", Mathf.Abs(ed.body.Inside(ed.body.Torso.InverseTransformPoint(dotW))) < 0.1f);
            float h0 = ed.working.sections[mid].height;
            ed.Fatten(mid, 0.06f);
            Expect("scrolling on a dot makes the body thicker there", ed.working.sections[mid].height > h0 + 0.05f);
            ed.Fatten(mid, -0.06f);
            float top0 = ed.body.Skin.RiseAt(ed.body.Skin.SectionZ(mid));
            ed.Bend(mid, 0.25f);
            Expect("dragging a dot up bends the spine up there", Mathf.Abs(ed.working.sections[mid].rise - 0.25f) < 0.001f
                && ed.body.Skin.RiseAt(ed.body.Skin.SectionZ(mid)) > top0 + 0.2f && FeetDown());
            ed.BeginSpineDrag(mid);
            var up = cam.ScreenPointToRay((Vector2)cam.WorldToScreenPoint(ed.DotWorld(mid) + Vector3.up * 0.2f));
            var moved = ed.PlaneDelta(up);
            Expect("the drag follows the cursor up", moved.y > 0.15f);
            ed.Bend(mid, 5f);
            Expect("but only so far", ed.working.sections[mid].rise < 2f && FeetDown());
            ed.EndSpineDrag();
            ed.Bend(mid, -ed.working.sections[mid].rise + 0.15f);

            // Pictures.
            ed.yaw = 140f; ed.pitch = 14f; ed.PlaceCamera();
            ed.PlacePart(arms, 0.8f, 95f);
            ed.PlacePart(CreaturePartCatalog.Get("eye_stalk"), 0.88f, 30f);
            ed.Refresh();
            ed.OpenFolder(1);
            Spork.UI.UiKit.CaptureWith(ed.Canvas, cam);
            // (The first frame drawn can have mixed-up colours, so it is drawn twice.)
            Render(cam, Path.Combine(outDir, "60-creature-editor.png"));
            Render(cam, Path.Combine(outDir, "60-creature-editor.png"));
            ed.yaw = 90f; ed.pitch = 6f; ed.PlaceCamera();
            ed.HoverAt(ed.HandleScreen(mid));
            Render(cam, Path.Combine(outDir, "61-creature-legs.png"));
            ed.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            // Test walk.
            ed.testWalk = true;
            ed.Refresh();
            float s0 = ed.body.stride;
            ed.body.walk = 1f;
            ed.body.Tick(0.3f, 2.5f);
            Expect("Test walk makes the legs step on the spot", ed.body.stride > s0 && ed.body.transform.localPosition == Vector3.zero);
            ed.testWalk = false;

            // No mouth, no walking.
            var mouth = ed.working.parts.First(p => p.id == "maw");
            ed.RemovePart(mouth);
            ed.Close();
            Expect("without a mouth, Walk! doesn't close the editor", ed.IsOpen && ed.InfoText == Spork.UI.CreatureEditor.NoMouth);
            ed.PlacePart(maw, 1f, 0f);
            int left = ed.budget;
            ed.working.name = "Longshanks";
            var made = ed.working.Clone();
            ed.Close();
            Expect("Walk! closes the editor and the creature walks off as made", !ed.IsOpen && game.mode == CreatureStageGame.Mode.Walking && game.hud.Canvas.enabled
                && game.design.name == "Longshanks" && game.design.legs.Count == made.legs.Count && game.dna == left
                && game.player.body.LegCount == made.legs.Count && Mathf.Abs(game.player.body.Lift - ed.body.Lift) < 0.001f);
            Expect("its legs are as long as shaped", Mathf.Abs(game.player.stats.legLength - CreatureStats.From(made).legLength) < 0.001f);
            Debug.Log("[Spork] creature editor check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the creatures' looks (two colours and a pattern, blinking eyes, one material each) and the creator's three
        /// modes, its handles that show only near the cursor, and undo and redo. Pictures of each mode.
        [MenuItem("Spork/Check Creature Look")]
        public static void CheckCreatureLook()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenCreatureStage();
            var ed = game.editor;
            var cam = game.cam.Cam;
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);

            // Colours and patterns.
            var d = CreatureDesign.Starter();
            d.pattern = CreaturePattern.Stripes;
            d.accentColor = new Color(0.2f, 0.3f, 0.9f, 1f);
            var back = d.Clone();
            Expect("the pattern and second colour are saved with the creature", back.pattern == CreaturePattern.Stripes && back.accentColor == d.accentColor);
            var old = JsonUtility.FromJson<CreatureDesign>("{\"name\":\"Old one\",\"bodyColor\":{\"r\":0.9,\"g\":0.6,\"b\":0.3,\"a\":1.0}}");
            Expect("a creature saved before patterns gets one that goes with its colour", old.pattern == CreaturePattern.Auto && old.Pattern > CreaturePattern.Plain && old.Accent.a == 1f && old.Accent != old.bodyColor);
            Expect("the wild creatures wear at least 4 different patterns", SpeciesLibrary.All.Select(e => e.design.Pattern).Distinct().Count() >= 4);
            var body = game.player.body;
            Expect("a whole creature shares one skin material", body.GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterial != CellAssets.glow).Select(r => r.sharedMaterial).Distinct().Count() == 1);
            Expect("two creatures in the same colours share it too", CreatureSkins.Of(d) == CreatureSkins.Of(back) && CreatureSkins.Of(d) != CreatureSkins.Of(old));
            bool closed = false, wide = false, together = true;
            for (int i = 0; i < 400; i++)
            {
                body.Animate(i * 0.02f);
                closed |= body.eyes[0].Closed > 0.8f;
                wide |= body.eyes[0].Closed == 0f;
                together &= body.eyes.All(e => Mathf.Abs(e.Closed - body.eyes[0].Closed) < 0.001f);
            }
            Expect("it blinks now and then, both eyes together", body.eyes.Count == 2 && closed && wide && together);
            // Both eyes follow the cursor, together: wherever it goes, they turn the same way.
            {
                Vector2 Turn(CreatureEye e) { var f = body.Torso.InverseTransformDirection(e.ball.forward) - body.Torso.InverseTransformDirection(e.frame.forward); return new Vector2(Vector3.Dot(f, body.Torso.InverseTransformDirection(e.frame.right)), f.y); }
                Vector2[] At(Vector3 local) { body.lookAt = body.Torso.TransformPoint(local); for (int i = 0; i < 60; i++) body.Animate(0f); return body.eyes.Select(Turn).ToArray(); }
                bool same = true;
                foreach (float z in new[] { 1f, 2.5f })
                {
                    var l = At(new Vector3(-1.5f, 0.3f, z)); var r = At(new Vector3(1.5f, 0.3f, z));
                    var up = At(new Vector3(0f, 1.8f, z)); var down = At(new Vector3(0f, -1.2f, z));
                    var across = Enumerable.Range(0, 2).Select(k => r[k].x - l[k].x).ToArray();
                    var tall = Enumerable.Range(0, 2).Select(k => up[k].y - down[k].y).ToArray();
                    same &= Mathf.Min(across[0], across[1]) > 0.1f && Mathf.Abs(across[0] - across[1]) < 0.05f && Mathf.Min(tall[0], tall[1]) > 0.1f && Mathf.Abs(tall[0] - tall[1]) < 0.05f;
                }
                body.lookAt = null;
                Expect("both eyes follow the cursor together, the same way and as far", same);
            }
            var head = body.Mount(new CreaturePart { id = "beak", along = 1f, around = 0f }).rot * Vector3.forward;
            Expect("a mouth on the nose points forward", head.z > 0.95f);

            // The creator.
            game.dna = 90;
            game.OpenEditor();
            Expect("it opens in Build", ed.Mode == Spork.UI.CreatureEditor.EditMode.Build && !ed.CanUndo && !ed.CanRedo);
            ed.yaw = 90f; ed.pitch = 6f; ed.PlaceCamera();
            var leg = ed.working.legs.First(l => !l.Left);
            ed.HoverAt(new Vector2(-5000f, -5000f));
            Expect("no handles show when the cursor is away", Enumerable.Range(0, 3).All(j => !ed.LegHandleShowing(leg.uid, j)));
            ed.HoverAt(ed.LegHandleScreen(leg.uid, 1));
            Expect("a leg's three handles show when the cursor is near it", Enumerable.Range(0, 3).All(j => ed.LegHandleShowing(leg.uid, j)));

            int parts0 = ed.working.parts.Count;
            var wings = CreaturePartCatalog.Get("wings_small");
            ed.PlacePart(wings, 0.6f, 70f);
            Expect("the creature does a little bounce when a part goes on", ed.body.bounce > 0.5f);
            ed.SetColor(new Color(0.92f, 0.36f, 0.33f));
            Expect("Undo takes the last change back", ed.CanUndo && ed.Undo() && ed.working.parts.Count == parts0 && ed.budget == 90);
            ed.PlacePart(wings, 0.6f, 70f);
            int afterWings = ed.budget;
            Expect("with its DNA, and it stays undone", ed.Undo() && ed.budget == 90 && ed.working.parts.Count == parts0);
            Expect("Redo puts it on again", ed.CanRedo && ed.Redo() && ed.working.parts.Count == parts0 + 2 && ed.budget == afterWings);
            ed.working.name = "Keepname";
            ed.Raise(0.1f);
            float raised = ed.body.Lift;
            ed.Undo();
            Expect("undoing a change of shape puts the shape back but not the name", ed.body.Lift < raised - 0.05f && ed.working.name == "Keepname");
            ed.Raise(0.1f);
            Expect("a new change clears Redo", ed.Undo() && ed.CanRedo && ed.AddLegs(0.45f, 120f) && ed.Undo() && ed.Redo() && !ed.CanRedo);
            while (ed.Undo()) { }
            Expect("Undo goes all the way back to the start", ed.working.parts.Count == parts0 && ed.budget == 90 && ed.working.LegPairs == 2 && !ed.CanUndo);

            Spork.UI.UiKit.CaptureWith(ed.Canvas, cam);
            ed.yaw = 140f; ed.pitch = 12f; ed.PlaceCamera();
            ed.OpenFolder(6);
            ed.PointAt("wings_small");
            Render(cam, Path.Combine(outDir, "60g-creator-build.png"));
            Render(cam, Path.Combine(outDir, "60g-creator-build.png"));
            ed.PointAt(null);

            ed.SetMode(Spork.UI.CreatureEditor.EditMode.Paint);
            ed.SetColor(new Color(1f, 0.6f, 0.35f));
            ed.SetAccent(new Color(0.62f, 0.36f, 0.66f));
            ed.SetPattern(CreaturePattern.Spots);
            var worn = ed.body.SkinMaterial;
            Expect("Paint changes the body colour, second colour and pattern at once", ed.working.bodyColor.r == 1f && ed.working.Accent.b > 0.6f && ed.working.Pattern == CreaturePattern.Spots
                && worn.GetColor("_BaseColor").r > 0.99f && worn.GetFloat("_Pattern") == (float)CreaturePattern.Spots
                && ed.body.GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterial != CellAssets.glow).All(r => r.sharedMaterial == worn));
            Render(cam, Path.Combine(outDir, "60h-creator-paint.png"));
            ed.SetMode(Spork.UI.CreatureEditor.EditMode.Try);
            ed.Try(0);
            Expect("Try it: Walk walks on the spot", ed.testWalk);
            ed.Try(2);
            Expect("and Dance dances", !ed.testWalk && ed.body.move == 2);
            for (int i = 0; i < 10; i++) { ed.body.Tick(0.05f, 0f); ed.body.Animate(i * 0.05f); }
            Render(cam, Path.Combine(outDir, "60i-creator-try.png"));
            ed.SetMode(Spork.UI.CreatureEditor.EditMode.Build);
            Expect("going back to Build stops it", !ed.testWalk && ed.body.move == 0);
            ed.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            ed.Close();
            Expect("the paint job walks off with it", game.design.pattern == CreaturePattern.Spots && game.player.body.SkinMaterial == worn);
            Debug.Log("[Spork] creature look check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: typing the secret code while walking opens the species maker; it lists the 20 placeholder species and
        /// 2 giants; New opens the editor with every part and a kind picker, and Done adds the species; Edit changes one;
        /// Delete asks first. (It saves to a scratch file here, never the real list.)
        [MenuItem("Spork/Check Species Maker")]
        public static void CheckSpeciesMaker()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenCreatureStage();
            var maker = game.maker;
            var ed = game.editor;
            string scratch = Path.GetFullPath("Temp/species-check.json");
            SpeciesLibrary.TestFile = scratch;
            SpeciesLibrary.UseForNow(SpeciesLibrary.Defaults());
            try
            {
                var all = SpeciesLibrary.All;
                Expect("there are 20 placeholder species and 2 giants", all.Count == 22 && all.Count(e => e.kind == CreatureKind.Giant) == 2
                    && all.Select(e => e.design.name).Distinct().Count() == 22);
                Expect("every placeholder can eat and see, and has a mix of kinds", all.All(e => CreatureStats.From(e.design).diet != Diet.None && CreatureStats.From(e.design).sight > 0f)
                    && all.Count(e => e.kind == CreatureKind.Shy) >= 5 && all.Count(e => e.kind == CreatureKind.Fierce) >= 5);
                Expect("giants are much bigger than the others", SpeciesLibrary.Scale(CreatureKind.Giant) >= 3f && SpeciesLibrary.Scale(CreatureKind.Shy) < 1f);

                foreach (char c in "hello" + CreatureStageGame.MakerCode) game.TypeForCheck(c);
                Expect("typing the code while walking opens the species maker", maker.IsOpen && game.mode == CreatureStageGame.Mode.Editing && !game.hud.Canvas.enabled);

                maker.NewSpecies();
                Expect("New opens the editor with every part and no DNA cost, and a kind picker", ed.IsOpen && ed.MakerMode && !maker.IsOpen
                    && ed.PlacePart(CreaturePartCatalog.Get("horn"), 0.95f, 0f) && ed.PlacePart(CreaturePartCatalog.Get("eye_reptile"), 0.85f, 50f));
                ed.working.name = "Check Beast";
                ed.working.lift = 0f;
                int count = all.Count;
                ed.Close();
                Expect("Done adds it to the list and saves, and the list comes back", all.Count == count + 1 && all.Last().design.name == "Check Beast"
                    && all.Last().design.parts.Any(p => p.id == "horn") && maker.IsOpen && File.Exists(scratch) && File.ReadAllText(scratch).Contains("Check Beast"));

                var first = all[0];
                maker.Edit(first);
                Expect("Edit opens that species", ed.IsOpen && ed.working.name == first.design.name);
                ed.working.name = "Renamed";
                Spork.UI.UiKit.CaptureWith(ed.Canvas, game.cam.Cam);
                ed.Close();
                Expect("and Done changes it in place", all[0].design.name == "Renamed" && all.Count == count + 1);

                var last = all.Last();
                maker.Delete(last);
                Expect("Delete asks first", all.Contains(last));
                maker.Delete(last);
                Expect("and the second press deletes it", !all.Contains(last) && all.Count == count);

                Spork.UI.UiKit.CaptureWith(maker.Canvas, game.cam.Cam);
                Render(game.cam.Cam, Path.Combine(Path.GetFullPath("Logs/previews"), "61b-species-maker.png"));
                maker.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                game.CloseMaker();
                Expect("Close goes back to walking", !maker.IsOpen && game.mode == CreatureStageGame.Mode.Walking && game.hud.Canvas.enabled);
            }
            finally
            {
                SpeciesLibrary.TestFile = null;
                SpeciesLibrary.Load();
                if (File.Exists(scratch)) File.Delete(scratch);
            }
            Debug.Log("[Spork] species maker check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        static Spork.CreatureStage.CreatureStageGame OpenCreatureStage()
        {
            ReleaseUiInput();
            if (!File.Exists(CreatureScenePath)) BuildCreatureStage();
            EditorSceneManager.OpenScene(CreatureScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<Spork.CreatureStage.CreatureStageGame>();
            Random.InitState(5);
            game.BuildWorld();
            game.player.scripted = true;
            game.Begin(null, 0);
            game.editor.Close();
            return game;
        }

        /// Check: the island has its three areas, sea, lake and cliffs; the creature walks where it's told on the ground,
        /// turns with the mouse, follows hills, jumps and lands, glides with wings, slithers without legs, sprints on stamina,
        /// can't walk into deep water, up cliffs or through trees; click-to-walk gets there; the camera stays behind it.
        [MenuItem("Spork/Check Creature Walking")]
        public static void CheckCreatureWalking()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenCreatureStage();
            var p = game.player;
            var island = game.island;
            const float dt = 1f / 30f;
            void Run(float seconds) { for (float t = 0f; t < seconds; t += dt) game.Step(dt); }
            void Reset(Vector3 at, float yaw = 0f)
            {
                p.transform.SetPositionAndRotation(new Vector3(at.x, Island.Height(at.x, at.z), at.z), Quaternion.Euler(0f, yaw, 0f));
                p.velocity = Vector3.zero; p.vy = 0f; p.grounded = true; p.move = Vector2.zero; p.walkTo = null;
                p.jumpHeld = p.jumpPressed = p.sprintHeld = false;
                p.stamina = 1f; p.tired = false;
                game.cam.yaw = yaw; game.cam.pitch = 16f; game.cam.Snap();
            }

            // The island.
            int beach = 0, forest = 0, hills = 0, land = 0, steep = 0;
            for (float x = -220f; x <= 220f; x += 8f)
                for (float z = -220f; z <= 220f; z += 8f)
                {
                    if (Island.Height(x, z) < 0.5f) continue;
                    land++;
                    var a = Island.AreaAt(x, z);
                    if (a == Spork.CreatureStage.Area.Beach) beach++; else if (a == Spork.CreatureStage.Area.Forest) forest++; else hills++;
                    if (Island.Normal(x, z).y < 0.62f) steep++;
                }
            Debug.Log($"[Spork] island: {land} land samples, beach {beach}, forest {forest}, hills {hills}, steep {steep}; hilltop {Island.HighestPoint}");
            Expect("the island has all three areas, each a good share of it", beach > land / 8 && forest > land / 8 && hills > land / 8);
            Expect("the beach is in the south and the hills in the north-west",
                Island.AreaAt(0f, -170f) == Spork.CreatureStage.Area.Beach && Island.AreaAt(-100f, 110f) == Spork.CreatureStage.Area.Hills);
            Expect("there are cliffs in the hills, and a hilltop well above the rest", steep > 10 && Island.HighestPoint.y > 25f);
            Expect("the sea is all round it, shallow at the edge and deep further out",
                Island.Height(0f, -260f) < -Island.WadeDepth && Island.Height(260f, 0f) < -Island.WadeDepth && Island.Height(0f, Island.CoastAt(0f, 230f) * 1.01f) > -Island.WadeDepth);
            Expect("the lake has water in it", Island.Depth(Island.LakeSpot.x, Island.LakeSpot.y) > 1.5f);
            Expect("the nest spot is dry land on the beach", Island.Height(Island.NestSpot.x, Island.NestSpot.y) > 0.8f && Island.AreaAt(Island.NestSpot.x, Island.NestSpot.y) == Spork.CreatureStage.Area.Beach);
            Expect("trees and rocks stand on it", island.obstacles.Count(o => o.tree) > 450 && island.obstacles.Count(o => !o.tree) > 30);
            var heights = island.obstacles.Where(o => o.tree && o.kind == 1).Select(o => o.crown - Island.Height(o.at.x, o.at.y)).ToList();
            Expect("the forest is thick, with short trees and tall ones", heights.Count > 350 && heights.Min() < 4.5f && heights.Max() > 9.5f);
            // The ground: smooth light (each corner leans with the slope) and colours in patches, not a triangle on each square.
            var chunk = island.ground.GetChild(island.ground.childCount / 2).GetComponent<MeshFilter>().sharedMesh;
            var cv = chunk.vertices; var cn = chunk.normals;
            int smooth = 0;
            for (int i = 0; i < cv.Length; i += 7) if (Vector3.Angle(cn[i], Island.Normal(cv[i].x, cv[i].z)) < 1f) smooth++;
            Expect("the ground's light is smooth, not flat triangles", smooth > cv.Length / 7 * 0.98f);
            // Colours fade smoothly: neighbouring corners are close in colour, and the mesh carries them, lit by the ground shader.
            int close = 0, pairs = 0;
            for (float gx = -150f; gx < 150f; gx += 9.7f)
                for (float gz = -150f; gz < 150f; gz += 9.3f)
                {
                    // Cliffs turn to rock quickly, as they should: only the gentle ground is checked.
                    if (Island.Out(gx, gz) > 0.85f || Island.Normal(gx, gz).y < 0.8f || Island.Normal(gx + Island.Step, gz).y < 0.8f) continue;
                    pairs++;
                    var c0 = Island.GroundColor(gx, gz); var c1 = Island.GroundColor(gx + Island.Step, gz);
                    if (Mathf.Abs(c0.r - c1.r) + Mathf.Abs(c0.g - c1.g) + Mathf.Abs(c0.b - c1.b) < 0.08f) close++;
                }
            Expect($"ground colours fade smoothly, with no blocky edges ({close} of {pairs} neighbours close)", close > pairs * 0.9f
                && chunk.colors.Length == cv.Length && island.ground.GetChild(0).GetComponent<MeshRenderer>().sharedMaterial.shader.name == "Spork/LandGround");
            // Grass is purple in the plains, a slight blue in the forest and a slight orange in the hills; the trees keep their own colours.
            {
                bool Purple(Color c) => c.b > c.g * 1.5f && c.r > c.g * 1.4f && c.r > c.b * 0.65f;
                bool Blue(Color c) => c.b > c.r * 1.3f && c.b > c.g * 1.3f && c.g > c.r && c.r > c.b * 0.5f;
                bool Orange(Color c) => c.r > c.g * 1.3f && c.g > c.b * 1.15f && c.b > c.r * 0.45f;
                Expect("grass is purple in the plains and on the fish stage's beach", Island.BeachGrass.Concat(Island.Blades[0]).Concat(Spork.FishStage.Bay.GrassBlades).Append(Spork.FishStage.Bay.GrassGround).All(Purple));
                Expect("a slight blue in the forest", Island.ForestFloor.Concat(Island.Blades[1]).All(Blue));
                Expect("and a slight orange in the hills", Island.HillGrass.Concat(Island.Blades[2]).All(Orange));
                Expect("the forest's trees are still blue and the hills' still orange", Island.BlueLeaves.b > Island.BlueLeaves.r * 2f && Island.OrangeLeaves.r > Island.OrangeLeaves.b * 2f);
            }
            Expect("there are places to find (the lake, the hilltop, each area)", island.places.Count >= 5);

            // Walking.
            var start = Spork.CreatureStage.CreatureStageGame.NestFront;
            Reset(start);
            Expect("it starts standing on the beach by the nest", Mathf.Abs(p.transform.position.y - Island.Height(start.x, start.z)) < 0.01f && p.grounded);
            p.move = new Vector2(0f, 1f);
            Run(2f);
            var moved = p.transform.position - start;
            Expect("W walks it forward (north, where the camera looks)", moved.z > p.MaxSpeed * 1.2f && Mathf.Abs(moved.x) < 0.5f);
            Expect("it stays on the ground as it walks", Mathf.Abs(p.transform.position.y - p.GroundY) < 0.02f);
            Expect("the legs walk while it moves", p.body.walk > 0.5f && p.body.steps > 2);
            Expect("the camera stays behind it", (game.cam.Cam.transform.position - p.transform.position).z < -1f);
            game.cam.Turn(new Vector2(90f / LandCamera_MouseTurn, 0f));
            var before = p.transform.position;
            Run(1.5f);
            var turned = p.transform.position - before;
            Expect("the mouse turns it: after a quarter turn W walks east", turned.x > p.MaxSpeed * 0.8f && Mathf.Abs(turned.z) < turned.x * 0.4f);
            Expect("and it faces the way it walks", Vector3.Angle(p.transform.forward, Vector3.right) < 20f);
            p.move = new Vector2(1f, 0f);
            before = p.transform.position;
            Run(1f);
            Expect("D steps it sideways (south, with the camera facing east)", (p.transform.position - before).z < -0.8f);

            // Sprinting.
            Reset(start);
            p.move = new Vector2(0f, 1f);
            Run(1f);
            float walkSpeed = p.velocity.magnitude;
            p.sprintHeld = true;
            Run(1f);
            Expect("Shift sprints faster and uses stamina", p.velocity.magnitude > walkSpeed * 1.3f && p.stamina < 0.9f);
            Run(6f);
            Expect("stamina runs out and it gets tired", p.tired && !p.Sprinting);

            // Jumping and gliding.
            Reset(start);
            p.jumpPressed = true;
            float top = 0f, y0 = p.transform.position.y;
            bool tucked = false;
            for (int i = 0; i < 90; i++) { game.Step(dt); top = Mathf.Max(top, p.transform.position.y - y0); tucked |= p.body.airborne; }
            Expect("Space jumps it off the ground and it lands again", top > 0.3f && p.grounded);
            float plainTop = top;
            var springy = p.design.Clone();
            foreach (var l in springy.legs) l.footId = "foot_spring";
            p.Apply(springy);
            Reset(start);
            p.jumpPressed = true;
            top = 0f;
            tucked = false;
            for (int i = 0; i < 90; i++) { game.Step(dt); top = Mathf.Max(top, p.transform.position.y - y0); tucked |= p.body.airborne; }
            Expect("spring feet jump higher", top > plainTop * 1.4f);
            Expect("in the air the legs tuck up", tucked);

            float FallTime(CreatureDesign d, bool hold)
            {
                p.Apply(d);
                Reset(start);
                p.transform.position += Vector3.up * 8f;
                p.grounded = false;
                p.jumpHeld = hold;
                float t = 0f;
                while (!p.grounded && t < 20f) { game.Step(dt); t += dt; }
                p.jumpHeld = false;
                return t;
            }
            var winged = CreatureDesign.Starter(); winged.AddPair("wings_small", 0.6f, 75f);
            float drop = FallTime(CreatureDesign.Starter(), true);
            float glide = FallTime(winged, true);
            float noHold = FallTime(winged, false);
            Debug.Log($"[Spork] falling 8 m: no wings {drop:0.00} s, wings held {glide:0.00} s, wings not held {noHold:0.00} s");
            Expect("with wings, holding Space glides down slowly", glide > drop * 2f && Mathf.Abs(noHold - drop) < 0.1f);
            var bigWings = CreatureDesign.Starter(); bigWings.AddPair("wings_big", 0.6f, 75f);
            Expect("big wings glide even longer", FallTime(bigWings, true) > glide * 1.3f);
            p.Apply(bigWings);
            Reset(start);
            p.jumpPressed = true;
            for (int i = 0; i < 12; i++) game.Step(dt);
            p.jumpPressed = true;
            game.Step(dt);
            Expect("big wings flap once more in the air", p.flapped && p.vy > 3f);

            // No legs.
            var slither = CreatureDesign.Bare(); slither.Add("maw", 1f, 0f); slither.AddPair("eye_blue", 0.86f, 58f);
            p.Apply(slither);
            Reset(start);
            p.move = new Vector2(0f, 1f);
            Run(2f);
            Expect("with no legs it slithers along, slower than walking", (p.transform.position - start).z > 0.8f && p.MaxSpeed < CreatureStats.From(CreatureDesign.Starter()).speed);
            p.Apply(CreatureDesign.Starter());

            // Limits.
            Reset(new Vector3(0f, 0f, -Island.CoastAt(0f, -200f) + 6f), 180f);
            p.move = new Vector2(0f, 1f);
            Run(10f);
            Expect("walking into the sea, it stops where the water gets deep", Island.Depth(p.transform.position.x, p.transform.position.z) <= Island.WadeDepth + 0.05f
                && Island.Out(p.transform.position.x, p.transform.position.z) > 0.97f);
            // Find a cliff: a spot where the ground rises steeply northward.
            Vector3? cliffFoot = null;
            for (float x = -200f; x < 100f && cliffFoot == null; x += 3f)
                for (float z = -50f; z < 200f; z += 1f)
                {
                    float h0 = Island.Height(x, z), h1 = Island.Height(x, z + 1.5f), h2 = Island.Height(x, z + 4f);
                    if (h1 - h0 > 1.15f * 1.5f * 1.3f && h2 - h0 > 3f && Island.Normal(x, z - 2f).y > 0.9f && Island.Depth(x, z) < 0f && !island.InObstacle(new Vector3(x, h0, z), 2f, out _)) { cliffFoot = new Vector3(x, h0, z - 1f); break; }
                }
            Expect("there is a cliff to test", cliffFoot.HasValue);
            if (cliffFoot.HasValue)
            {
                Reset(cliffFoot.Value);
                p.move = new Vector2(0f, 1f);
                Run(3f);
                Expect("it can't walk up a cliff", p.transform.position.y < cliffFoot.Value.y + 1.5f);
            }
            var tree = island.obstacles.First(o => o.tree && Island.Normal(o.at.x, o.at.y).y > 0.95f);
            Reset(new Vector3(tree.at.x, 0f, tree.at.y - 4f));
            p.move = new Vector2(0f, 1f);
            for (int i = 0; i < 60; i++)
            {
                game.Step(dt);
                var q = p.transform.position;
                if ((new Vector2(q.x, q.z) - tree.at).magnitude < tree.radius) { Expect("it can't walk through a tree trunk", false); break; }
            }

            // Click to walk.
            Reset(start);
            p.SetPointerMode(true);
            p.walkTo = start + new Vector3(6f, 0f, 8f);
            Run(6f);
            Expect("clicking the ground walks it there and it stops", p.walkTo == null && new Vector2(p.transform.position.x - start.x - 6f, p.transform.position.z - start.z - 8f).magnitude < 1.2f);
            Vector3 hit;
            bool found = game.cam.GroundUnder(new Vector2(game.cam.Cam.pixelWidth * 0.5f, game.cam.Cam.pixelHeight * 0.3f), out hit);
            Expect("a click on the screen finds the ground under it", found && Mathf.Abs(hit.y - Island.Height(hit.x, hit.z)) < 0.1f);
            p.move = new Vector2(0f, 1f);
            p.walkTo = hit;
            Run(0.1f);
            Expect("W/A/S/D cancels click-to-walk", p.walkTo == null);
            p.SetPointerMode(false);
            Expect("Tab again hides the pointer and forgets the spot", !p.pointerMode && p.walkTo == null);

            // The camera is never inside a tree or under the ground.
            int bad = 0;
            Reset(start);
            p.move = new Vector2(0f, 1f);
            for (int i = 0; i < 300; i++)
            {
                if (i % 40 == 0) game.cam.Turn(new Vector2(300f, 0f));
                game.Step(dt);
                var c = game.cam.Cam.transform.position;
                if (c.y < Island.Height(c.x, c.z) + 0.2f) bad++;
            }
            Expect("the camera never goes under the ground", bad == 0);
            Debug.Log("[Spork] creature walking check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the fish from the fish stage's ending arrives in the creature stage as a land creature (its colour, its
        /// parts, legs from its fins), with its DNA plus the start bonus, standing by the nest; played on its own the stage
        /// starts with the starter creature. The creature stage is in the build, after the fish stage.
        [MenuItem("Spork/Check Creature Handoff")]
        public static void CheckCreatureHandoff()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var scenes = EditorBuildSettings.scenes;
            Expect("the creature stage is in the build, right after the fish stage", scenes.Length >= 4 && scenes[2].path == FishScenePath && scenes[3].path == CreatureScenePath && scenes[3].enabled);
            Expect("its scene name matches the one the fish stage loads", Path.GetFileNameWithoutExtension(CreatureScenePath) == Spork.Gameplay.StageHandoff.CreatureScene);

            var fish = FishDesign.Starter();
            fish.name = "Splashy";
            fish.bodyColor = new Color(0.9f, 0.2f, 0.6f);
            fish.parts.RemoveAll(p => p.id == "snout");
            fish.Add("fangs", 1f, 0f);
            fish.Add("backfin", 0.5f, 0f);
            Spork.Gameplay.StageHandoff.TakeFish();
            Spork.Gameplay.StageHandoff.StoreFish(fish, 17);
            fish.name = "changed after";
            ReleaseUiInput();
            if (!File.Exists(CreatureScenePath)) BuildCreatureStage();
            EditorSceneManager.OpenScene(CreatureScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CreatureStageGame>();
            game.BuildWorld();
            game.player.scripted = true;
            game.BeginFromHandoff();
            var d = game.design;
            Expect("the fish arrives with its name and colour", d.name == "Splashy" && d.bodyColor.r > 0.85f && d.bodyColor.b > 0.55f);
            Expect("its fang jaw is now a meat-eating maw, its back fin a crest, its eyes still eyes",
                d.parts.Any(p => p.id == "maw") && d.parts.Any(p => p.id == "crest") && d.parts.Count(p => p.id == "eye_blue") == 2 && game.player.stats.diet == Diet.Carnivore);
            Expect("its fins became legs", d.LegPairs == 2 && game.player.body.LegCount == 4);
            Expect("its DNA carries over, plus 30 to start", game.dna == 17 + CreatureStageGame.StartBonusDna);
            Expect("the stage opens in the creature editor with the new creature, saying it grew legs", game.mode == CreatureStageGame.Mode.Editing && game.editor.IsOpen && game.editor.NewCreature
                && game.editor.working.name == "Splashy" && !game.hud.Canvas.enabled && game.editor.budget == game.dna);
            Expect("the free extras (claw foot, crest, small wings) and the fish's own parts are unlocked; found-only parts are locked",
                new[] { "foot_claw", "crest", "wings_small", "leg", "foot_plain", "maw", "eye_blue", "eye_green", "arms" }.All(game.unlocked.Contains)
                && new[] { "horn", "foot_hoof", "wings_big", "frill", "plume", "tailclub", "eye_reptile" }.All(x => !game.unlocked.Contains(x)));
            game.editor.Close();
            var at = game.player.transform.position;
            Expect("it stands on the beach by its nest, walking", game.mode == CreatureStageGame.Mode.Walking && (new Vector2(at.x, at.z) - Island.NestSpot).magnitude < 12f
                && Mathf.Abs(at.y - Island.Height(at.x, at.z)) < 0.01f);
            Expect("the hand-off is used up (once)", !Spork.Gameplay.StageHandoff.FishWaiting);
            game.BeginFromHandoff();
            game.editor.Close();
            Expect("with nothing handed over it starts with the starter creature", game.design.name == CreatureDesign.Starter().name && game.dna == CreatureStageGame.StartBonusDna);
            Debug.Log("[Spork] creature handoff check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: shaking a tree drops its fruit (once, until it regrows); plant-eaters eat fruit and berries, meat-eaters
        /// meat, omnivores both; eating heals and gives DNA and XP; XP fills the brain bar's 8 segments, each growing the
        /// creature; new places give XP once; the grass and bushes are there.
        [MenuItem("Spork/Check Creature Food")]
        public static void CheckCreatureFood()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenCreatureStage();
            var p = game.player;
            var food = game.food;
            const float dt = 1f / 30f;
            void Run(float seconds) { for (float t = 0f; t < seconds; t += dt) game.Step(dt); }
            void Stand(Vector3 at, float yaw = 0f)
            {
                p.transform.SetPositionAndRotation(new Vector3(at.x, Island.Height(at.x, at.z), at.z), Quaternion.Euler(0f, yaw, 0f));
                p.velocity = Vector3.zero; p.move = Vector2.zero; p.grounded = true;
                game.cam.yaw = yaw; game.cam.Snap();
            }
            // Puts the creature so its mouth is right at a spot on the ground.
            void MouthOn(Vector3 at)
            {
                var off = p.body.MouthPoint - p.transform.position;
                off.y = 0f;
                Stand(at - off, p.transform.eulerAngles.y);
            }
            CreatureDesign Mouth(string id) { var d = CreatureDesign.Starter(); d.parts.RemoveAll(x => x.id == "snout_land"); d.Add(id, 1f, 0f); return d; }

            int allTrees = game.island.obstacles.Count(o => o.tree);
            Expect("only some trees carry fruit (about 3 in 10), and there are berry bushes and grass", food.trees.Count == game.island.obstacles.Count(o => o.tree && o.fruit)
                && food.trees.Count > allTrees * 0.2f && food.trees.Count < allTrees * 0.42f
                && food.RipeTrees == food.trees.Count && food.bushes.Count > 50 && game.island.grassTufts > 4000);
            Expect("each area's trees have their own fruit", food.trees.Select(t => t.o.kind).Distinct().Count() == 3);
            Expect("fruit trees wear their own leaf colour", food.trees.All(t => t.o.model.name.StartsWith("fruit ")) && game.island.obstacles.Where(o => o.tree && !o.fruit).All(o => !o.model.name.StartsWith("fruit ")));
            Expect("bushes are colourful, not green and not rock grey", LandFood.BushColor.All(c => (c.g < c.r || c.g < c.b) && Mathf.Max(c.r, Mathf.Max(c.g, c.b)) - Mathf.Min(c.r, Mathf.Min(c.g, c.b)) > 0.3f) && food.bushes.All(b => b.model.Find("stem") != null));

            // Shaking a tree.
            var tree = food.trees.First(t => Island.Normal(t.o.at.x, t.o.at.y).y > 0.97f && Island.Depth(t.o.at.x, t.o.at.y) < -1.5f);
            p.Apply(CreatureDesign.Starter());
            var spot = new Vector3(tree.o.at.x, 0f, tree.o.at.y - tree.o.radius - p.Radius - 0.4f);
            Stand(spot);
            game.Step(dt);
            Expect("next to a ripe tree the hint says left click shakes it", game.hud.Hint.Contains("shake the tree"));
            int before = food.items.Count;
            p.bitePressed = true;
            game.Step(dt);
            int fell = food.items.Count - before;
            Expect("left click shakes 2 to 4 fruit off it", fell >= LandFood.DropMin && fell <= LandFood.DropMax && !tree.ripe && !tree.hanging.gameObject.activeSelf);
            Run(LandFood.FallTime + 0.1f);
            var dropped = food.items.Where(f => f.kind == LandFoodKind.Fruit).ToList();
            Expect("the fruit falls from the leaves and lands round the trunk", dropped.Count == fell && dropped.All(f => f.Landed && Mathf.Abs(f.model.position.y - f.at.y) < 0.3f
                && (new Vector2(f.at.x, f.at.z) - tree.o.at).magnitude < tree.o.radius + LandFood.DropFar + 0.1f));
            int count = food.items.Count;
            p.bitePressed = true;
            game.Step(dt);
            Expect("a shaken tree drops nothing more until it regrows, and the hint goes", food.items.Count == count && !game.hud.Hint.Contains("shake"));

            // Eating a fruit.
            int dna0 = game.dna, xp0 = game.xp, eaten0 = game.eaten;
            p.health = 0.5f;
            var fruit = dropped[0];
            MouthOn(fruit.at);
            game.Step(dt);
            Expect("walking the mouth onto fruit eats it", !food.items.Contains(fruit) && game.eaten == eaten0 + 1);
            Expect("eating heals, and gives DNA and its XP (6)", p.health > 0.5f + CreatureStageGame.FoodHeal * 0.9f && game.dna == dna0 + CreatureStageGame.FruitDna && game.xp == xp0 + Brain.EatXp);
            foreach (var f in food.items.ToList()) food.Eat(f);

            // Diets.
            var open = spot + new Vector3(0f, 0f, -12f);
            bool Eats(string mouthId, LandFoodKind kind)
            {
                p.Apply(Mouth(mouthId));
                Stand(open);
                var at = p.transform.position + p.transform.forward * 3f;
                var item = kind == LandFoodKind.Meat ? food.DropMeat(at) : food.DropFruit(at, 0);
                MouthOn(item.at);
                game.Step(dt);
                bool ate = !food.items.Contains(item);
                if (!ate) food.Eat(item);
                return ate;
            }
            Expect("a beak eats fruit but not meat", Eats("beak", LandFoodKind.Fruit) && !Eats("beak", LandFoodKind.Meat));
            Expect("a fang maw eats meat but not fruit", Eats("maw", LandFoodKind.Meat) && !Eats("maw", LandFoodKind.Fruit));
            Expect("a snout eats both", Eats("snout_land", LandFoodKind.Fruit) && Eats("snout_land", LandFoodKind.Meat));
            // A neck like a giraffe's: the mouth is far above the ground, but it bends down to eat.
            var tall = Mouth("beak");
            for (int i = 0; i < tall.sections.Count; i++) tall.sections[i].rise += 3f * Mathf.InverseLerp(tall.sections.Count * 0.5f, 0f, i);
            p.Apply(tall);
            Stand(open);
            var under = p.body.MouthPoint;
            var low = food.DropFruit(under, 0);
            float up = under.y - low.at.y;
            game.Step(dt);
            Expect($"a mouth on a long raised neck ({up:0.0} m up) still eats off the ground", up > 2.5f && !food.items.Contains(low));
            if (food.items.Contains(low)) food.Eat(low);
            Expect("meat gives more DNA than fruit", CreatureStageGame.MeatDna > CreatureStageGame.FruitDna);

            // Berries.
            p.Apply(Mouth("beak"));
            var bush = food.bushes.First(b => b.left == LandFood.BerriesPerBush);
            MouthOn(bush.at);
            int e0 = game.eaten;
            Run(CreatureStageGame.BerryGap * 1.5f);
            Expect("walking into a bush eats its berries one at a time", bush.left == LandFood.BerriesPerBush - 2 && game.eaten == e0 + 2);
            Run(CreatureStageGame.BerryGap * (LandFood.BerriesPerBush + 1));
            Expect("a bare bush gives no more", bush.left == 0 && game.eaten == e0 + LandFood.BerriesPerBush);
            p.Apply(Mouth("maw"));
            Stand(bush.at + new Vector3(0f, 0f, 25f));
            while (game.island.InObstacle(p.transform.position, 2f, out _) || Island.Depth(p.transform.position.x, p.transform.position.z) > 0f) Stand(p.transform.position + new Vector3(3f, 0f, 0f));
            Run(LandFood.BushRegrow + 1f);
            Expect("bushes grow their berries back", bush.left > 0);
            Run(LandFood.TreeRegrow);
            Expect("trees grow their fruit back", tree.ripe);

            // Arms pick fruit one at a time.
            var armed = CreatureDesign.Starter();
            armed.AddPair("arms", 0.78f, 100f);
            p.Apply(armed);
            Stand(spot);
            game.Step(dt);
            Expect("with arms, the hint says left click picks a fruit", game.hud.Hint.Contains("pick a fruit"));
            int pickDna = game.dna, pickItems = food.items.Count, left0 = tree.left;
            p.bitePressed = true;
            game.Step(dt);
            Run(CreatureStageGame.PickTime * 0.4f);
            Expect("the arms reach up", game.Picking && p.body.armReach > 0.5f);
            Run(CreatureStageGame.PickTime);
            Expect("and it eats the fruit it picked (nothing falls to the ground)", game.dna == pickDna + CreatureStageGame.FruitDna && food.items.Count == pickItems
                && tree.left == left0 - 1 && tree.ripe && !game.Picking);
            for (int k = 0; k < LandFood.DropMax + 2; k++) { p.bitePressed = true; game.Step(dt); Run(CreatureStageGame.PickTime + 0.1f); }
            Expect("picking the last one leaves the tree bare until it regrows", !tree.ripe && tree.left == 0 && game.dna == pickDna + CreatureStageGame.FruitDna * left0);
            Run(LandFood.TreeRegrow);
            Expect("then it has fruit again", tree.ripe && tree.left == LandFood.DropMax);
            p.Apply(CreatureDesign.Starter());
            var rotting = food.DropFruit(p.transform.position + new Vector3(4f, 0f, 0f), 1);
            Run(LandFood.FruitLasts + 1f);
            Expect("fruit nobody eats goes off after a while", !food.items.Contains(rotting));

            // The brain bar.
            game.xp = 0;
            game.found.Clear();
            p.power = 1f;
            float slow = p.MaxSpeed, hop = p.JumpSpeed, weak = game.AttackPower, wide = p.Radius, far = game.cam.creatureSize;
            bool Same() => p.transform.localScale == Vector3.one && p.size == 1f && Mathf.Approximately(p.Radius, wide) && Mathf.Approximately(game.cam.creatureSize, far);
            int ups = 0, full = 0;
            game.OnBrainUp = n => ups++;
            game.OnBrainFull = () => full++;
            game.AddXp(Brain.PerSegment - 1);
            Expect("99 XP doesn't fill a segment yet (it shows part full)", ups == 0 && game.hud.brainFill[0].fillAmount > 0.95f && game.hud.brainFill[0].fillAmount < 1f && game.hud.xpText.text.Contains("99"));
            game.AddXp(1);
            Expect("100 XP fills a segment, makes the creature stronger and says so", ups == 1 && game.hud.brainFill[0].fillAmount == 1f && Mathf.Approximately(p.power, 1f + Brain.PowerPerSegment)
                && game.hud.LastToast.Contains("brain grew"));
            Expect("but it stays the same size", Same());
            game.AddXp(Brain.Total);
            Expect("800 XP fills the whole bar (8 segments), and no more", Brain.Total == 800 && game.hud.brainFill.Length == 8 && game.xp == Brain.Total && ups == 2 && full == 1 && game.hud.brainFill.All(f => f.fillAmount == 1f)
                && Mathf.Approximately(p.power, Brain.PowerAt(Brain.Total)));
            var powers = Enumerable.Range(0, Brain.Segments + 1).Select(l => Brain.PowerAt(l * Brain.PerSegment)).ToArray();
            Expect($"every level makes it stronger, the last three only a little ({string.Join(", ", powers.Select(s => s.ToString("0.00")))})", Enumerable.Range(1, Brain.Segments).All(l => powers[l] > powers[l - 1] + 0.02f)
                && Mathf.Approximately(powers[5], 1.64f) && powers[8] < 1.75f);
            Expect($"with a full brain it is still the same size, but faster, jumps higher and hits harder (speed {slow:0.0} to {p.MaxSpeed:0.0}, jump {hop:0.0} to {p.JumpSpeed:0.0}, hit {weak:0.00} to {game.AttackPower:0.00})",
                Same() && p.MaxSpeed > slow * 1.1f && p.JumpSpeed > hop * 1.05f && game.AttackPower > weak * 1.3f);
            p.Apply(p.design);
            Expect("changing it in the maker doesn't make it bigger either", Same());
            var bar = (RectTransform)game.hud.brainFill[0].transform.parent.parent;
            Expect("all eight fit in the bar, clear of the XP and the DNA beside them", Enumerable.Range(0, 8).All(i => { var r = (RectTransform)game.hud.brainFill[i].transform.parent; return r.offsetMin.x >= 126f && r.offsetMax.x <= bar.rect.width - 124f; }) && bar.rect.width < 900f);
            game.AddXp(50);
            Expect("XP past the top is ignored", game.xp == Brain.Total && full == 1);
            Expect("a full brain bar starts the hilltop ending", game.mode == CreatureStageGame.Mode.Ending && game.ending.Active);
            game.ending.Stop();

            // Places.
            game.xp = 0;
            p.power = 1f;
            game.found.Clear();
            foreach (var pl in game.island.places) if (pl.name != "the lake") game.found.Add(pl.name);
            var lake = game.island.places.First(x => x.name == "the lake");
            Stand(lake.at + new Vector3(0f, 0f, -(Island.LakeRadius + 3f)));
            Run(0.6f);
            Expect("reaching the lake finds it: a message and its XP (15)", game.found.Contains("the lake") && game.xp == Brain.PlaceXp && game.hud.LastToast.Contains("lake"));
            Run(1.2f);
            Expect("finding it again gives nothing", game.xp == Brain.PlaceXp);
            Debug.Log("[Spork] creature food check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the species live at nests spread over the island; shy ones run, calm ones ignore you until bitten,
        /// fierce ones guard their nest; biting lowers health, a beaten creature drops meat and gives XP once; beating a
        /// whole nest beats the species (XP and a part, nest left empty); giants are huge, chase, take many hits and give
        /// 155 XP; dying wakes you at the nest with a tenth less DNA. Pictures 66 and 68.
        [MenuItem("Spork/Check Creature Fighting")]
        public static void CheckCreatureFighting()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenCreatureStage();
            var p = game.player;
            var wild = game.wild;
            const float dt = 1f / 30f;
            void Run(float seconds) { for (float t = 0f; t < seconds; t += dt) game.Step(dt); }
            void Stand(Vector3 at, float yaw = 0f)
            {
                p.transform.SetPositionAndRotation(new Vector3(at.x, Island.Height(at.x, at.z), at.z), Quaternion.Euler(0f, yaw, 0f));
                p.velocity = Vector3.zero; p.move = Vector2.zero; p.grounded = true; p.sprintHeld = false;
                game.cam.yaw = yaw; game.cam.Snap();
            }
            // Stands the player right next to a creature, facing it.
            void FaceUp(WildCreature w)
            {
                var dir = (p.transform.position - w.Position); dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
                var at = w.Position + dir.normalized * (w.Radius + p.Radius + 0.3f);
                Stand(at, Quaternion.LookRotation(-dir.normalized).eulerAngles.y);
            }
            void Bite(WildCreature w) { FaceUp(w); p.bitePressed = true; game.Step(dt); Run(Spork.CreatureStage.CreatureStageGame.AttackGap); }
            // No mouth: it eats nothing (so meat stays put and only fighting gives XP), and every place counts as found already.
            var fighter = CreatureDesign.Starter();
            fighter.parts.RemoveAll(x => CreaturePartCatalog.Get(x.id)?.group == CreaturePartGroup.Mouth);
            p.Apply(fighter);
            foreach (var pl in game.island.places) game.found.Add(pl.name);

            // The nests.
            var nests = wild.nests;
            Expect("20 species live at their own nests, 3 to 5 creatures each", nests.Count == 20 && nests.All(n => n.members.Count >= 3 && n.members.Count <= 5));
            Expect("the nests are spread over all three areas", nests.Select(n => Island.AreaAt(n.at.x, n.at.z)).Distinct().Count() == 3);
            Expect("nests are apart from each other and from your nest, on dry land", nests.All(n => (new Vector2(n.at.x, n.at.z) - Island.NestSpot).magnitude >= Wildlife.NestFromHome
                && nests.All(o => o == n || (o.at - n.at).magnitude >= Wildlife.NestGap) && Island.Depth(n.at.x, n.at.z) < -1f));
            Expect("there are 2 giants, about 4 times your size", wild.giants.Count == 2 && wild.giants.All(g => Mathf.Approximately(g.size, 4f)));
            Expect("the creatures look like their species (built from its design)", wild.all.All(w => w.body.design == w.entry.design));

            // Far from everything: nothing chases.
            Stand(Spork.CreatureStage.CreatureStageGame.NestFront);
            Run(1f);
            Expect("at your nest nobody comes after you", wild.all.All(w => w.state != WildCreature.State.Chase));

            // Wandering.
            var calmNest = nests.First(n => n.entry.kind == CreatureKind.Calm);
            var calm = calmNest.members[0];
            var startAt = calm.Position;
            Run(8f);
            Expect("creatures wander round their nest", (calm.Position - startAt).magnitude > 0.5f && calmNest.members.All(m => (m.Position - calmNest.at).magnitude < Wildlife.NestRoam + 4f));

            // Calm: walking up does nothing; a bite makes it fight back.
            FaceUp(calm);
            Run(2f);
            Expect("a calm creature ignores you when you walk up", calm.state != WildCreature.State.Chase && p.health > 0.99f);
            game.Step(dt);
            Expect("next to a creature the hint says left click fights it", game.hud.Hint.Contains("fight the " + calm.Name));
            float h0 = calm.health;
            Bite(calm);
            Expect("biting lowers its health and shows its health bar", calm.health < h0 && game.hud.TargetName.Contains(calm.Name) && game.hud.TargetHealth < 1f);
            Expect("and it fights back", calm.state == WildCreature.State.Chase && calmNest.fought);
            Run(2.5f);
            Expect("its bites hurt you", p.health < 0.99f);

            // Beating it.
            int xp0 = game.xp, meat0 = game.food.items.Count(i => i.kind == LandFoodKind.Meat);
            p.health = 1f;
            for (int i = 0; i < 20 && calm.Awake; i++) Bite(calm);
            Expect("a few bites beat it: it falls over", calm.state == WildCreature.State.Beaten && calm.health <= 0f && i0(calm));
            bool i0(WildCreature w) => Vector3.Angle(w.transform.up, Vector3.up) > 45f;
            Expect($"it drops meat and gives 20 XP (xp +{game.xp - xp0}, meat {game.food.items.Count(i => i.kind == LandFoodKind.Meat) - meat0})", game.food.items.Count(i => i.kind == LandFoodKind.Meat) == meat0 + 1 && game.xp == xp0 + Brain.BeatXp);

            // A beaten creature gets up again later at its nest; beating it again gives no more XP.
            Run(Wildlife.GetUpAfter + 1f);
            Expect("later it gets up again at its nest", calm.Awake && calm.health >= calm.maxHealth && (calm.Position - calmNest.at).magnitude < 6f);

            // The whole nest: the species is beaten.
            int unlocked0 = game.unlocked.Count;
            xp0 = game.xp;
            int others = calmNest.members.Count - 1;
            foreach (var m in calmNest.members)
            {
                for (int i = 0; i < 20 && m.Awake; i++) { p.health = 1f; Bite(m); }
            }
            Expect($"beating the whole nest beats the species: XP for each new one, species XP, and a part found (xp +{game.xp - xp0}, beaten {calmNest.beaten}, parts +{game.unlocked.Count - unlocked0})",
                calmNest.beaten && game.xp == xp0 + others * Brain.BeatXp + Brain.SpeciesBeatXp && game.unlocked.Count == unlocked0 + 1 && game.hud.LastToast.Contains("new part"));
            Run(Wildlife.GetUpAfter + 1f);
            Expect("its nest is left empty after that", calmNest.members.All(m => m.gone && !m.gameObject.activeSelf));

            // Shy: runs from a fast player.
            var shyNest = nests.First(n => n.entry.kind == CreatureKind.Shy);
            var shy = shyNest.members[0];
            // Moves the player 4 m from the shy creature and presses W (looking `turn` degrees off it) for a moment.
            bool Runs(bool sprint, float turn)
            {
                foreach (var m in shyNest.members) { m.state = WildCreature.State.Wander; m.angry = false; }
                FaceUp(shy);
                p.transform.position -= p.transform.forward * 3f;
                p.stamina = 1f; p.tired = false;
                game.cam.yaw = p.transform.eulerAngles.y + turn;
                p.move = Vector2.up; p.sprintHeld = sprint;
                bool ran = false;
                for (int i = 0; i < 12; i++) { game.Step(dt); ran |= shy.state == WildCreature.State.Flee; }
                p.move = Vector2.zero; p.sprintHeld = false; p.velocity = Vector3.zero;
                return ran;
            }
            Expect("a shy creature stays when you walk up to it", !Runs(false, 0f));
            Expect("and when you run past, not at it", !Runs(true, 120f));
            Expect("it runs away when you run at it", Runs(true, 0f));
            foreach (var m in shyNest.members) { m.state = WildCreature.State.Wander; m.angry = false; }
            FaceUp(shy);
            wild.Hit(shy, 0f);
            game.Step(dt);
            Expect("and when you attack it", shy.state == WildCreature.State.Flee);

            // Fierce: attacks near its nest.
            var fierceNest = nests.First(n => n.entry.kind == CreatureKind.Fierce);
            p.health = 1f;
            int deaths0 = game.deaths;
            Stand(fierceNest.at + new Vector3(Wildlife.GuardRadius * 0.6f, 0f, 0f), -90f);
            Run(4f);
            int guards = fierceNest.members.Count(m => m.state == WildCreature.State.Chase);
            Expect($"fierce creatures attack you near their nest ({guards} come after you, health {p.health:0.00}, deaths {game.deaths - deaths0}), but not so hard you can't get away", guards >= 1 && guards <= Wildlife.Guards && p.health < 1f && game.deaths == deaths0);
            // Running away far enough: they give up.
            var away = fierceNest.at + new Vector3(Wildlife.ChaseGiveUp + 15f, 0f, 0f);
            Stand(away, 90f);
            Run(0.5f);
            Expect("run far enough and they give up", fierceNest.members.All(m => m.state != WildCreature.State.Chase));

            // Dying.
            game.dna = 100;
            p.health = 0.01f;
            Stand(fierceNest.at + new Vector3(3f, 0f, 0f), -90f);
            Run(3f);
            Expect($"beaten: you wake at your nest with full health and a tenth less DNA (deaths {game.deaths - deaths0}, dna {game.dna}, health {p.health:0.00}, from nest {(p.transform.position - Spork.CreatureStage.CreatureStageGame.NestFront).magnitude:0.0})", game.deaths == deaths0 + 1 && game.dna == 90 && p.health > 0.95f
                && (p.transform.position - Spork.CreatureStage.CreatureStageGame.NestFront).magnitude < 3f && game.hud.LastToast.Contains("woke up at the nest"));

            // Pictures: a fight.
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var cam = game.cam.Cam;
            var showNest = nests.First(n => n.entry.kind == CreatureKind.Fierce && n != fierceNest);
            var foe = showNest.members[0];
            p.health = 0.7f;
            FaceUp(foe);
            game.cam.yaw = p.transform.eulerAngles.y + 30f; game.cam.pitch = 14f; game.cam.Snap();
            p.bitePressed = true;
            Run(0.6f);
            game.cam.Snap();
            Render(cam, Path.Combine(outDir, "66-creature-fight.png"));

            // Eating what you beat: only with a mouth that eats meat, bite by bite.
            var prey = nests.First(n => n.entry.kind == CreatureKind.Calm && n != calmNest).members[0];
            foreach (var w in wild.all) { w.angry = false; if (w.state == WildCreature.State.Chase) w.state = WildCreature.State.Wander; }
            // Away from the others at its nest, so they aren't in the way.
            var quiet = prey.nest.at + new Vector3(16f, 0f, 0f);
            prey.transform.position = new Vector3(quiet.x, Island.Height(quiet.x, quiet.z), quiet.z);
            FaceUp(prey);
            wild.Hit(prey, 999f);
            foreach (var item in game.food.items.ToList()) game.food.Eat(item);
            bool TryEat(string mouthId)
            {
                var d = fighter.Clone();
                d.Add(mouthId, 1f, 0f);
                p.Apply(d);
                Stand(prey.Position);
                var off = p.body.MouthPoint - p.transform.position; off.y = 0f;
                Stand(prey.Position - off);
                int bites = prey.bitesTaken;
                game.Step(dt);
                return prey.bitesTaken > bites;
            }
            Expect("a plant-eater can't eat a beaten creature", !TryEat("beak") && game.hud.Hint.Contains("can't eat meat"));
            Run(CreatureStageGame.BerryGap);
            p.health = 0.5f;
            int eatDna = game.dna, eatXp = game.xp;
            Expect("a meat-eater takes a bite out of it: health, DNA and XP", TryEat("maw") && p.health > 0.5f + CreatureStageGame.FoodHeal * 0.9f && game.dna == eatDna + CreatureStageGame.MeatDna && game.xp == eatXp + Brain.EatXp);
            Expect("it gets smaller, and the hint says how many bites are left", prey.transform.localScale.x < prey.size * 0.95f && game.hud.Hint.Contains("bites left"));
            Render(cam, Path.Combine(outDir, "72-creature-eating.png"));
            for (int i = 0; i < 12 && !prey.EatenUp; i++) Run(CreatureStageGame.BerryGap);
            game.Step(dt);
            Expect("after the last bite nothing is left", prey.EatenUp && !prey.gameObject.activeSelf && prey.bitesTaken == prey.Bites);
            int bitesDone = prey.bitesTaken;
            Run(CreatureStageGame.BerryGap * 2f);
            Expect("and it gives no more", prey.bitesTaken == bitesDone);
            p.Apply(fighter);
            Run(Wildlife.GetUpAfter + Wildlife.BodyStays);
            Expect("later there is one at its nest again, whole", prey.Awake && prey.bitesTaken == 0 && Mathf.Approximately(prey.transform.localScale.x, prey.size));

            // Giants.
            var giant = wild.giants[0];
            Expect($"giants are slow: walking gets you away (you {p.MaxSpeed:0.0}, giants {string.Join(", ", wild.giants.Select(g => (g.Speed * 1.15f).ToString("0.0")))} chasing)", wild.giants.All(g => g.Speed * 1.15f < p.MaxSpeed * 0.8f));
            p.health = 1f;
            xp0 = game.xp;
            unlocked0 = game.unlocked.Count;
            Stand(giant.Position + new Vector3(Wildlife.GiantNotice * 0.6f, 0f, 0f), -90f);
            Run(1f);
            Expect("a giant chases you if you come close", giant.state == WildCreature.State.Chase);
            {
                // From the side, far enough back to see the giant and the player together.
                var mid = (giant.Position + p.transform.position) * 0.5f;
                var across = Vector3.Cross(Vector3.up, (giant.Position - p.transform.position).normalized);
                game.cam.follow = false;
                cam.transform.position = mid + across * 26f + Vector3.up * 9f;
                cam.transform.LookAt(mid + Vector3.up * 3f);
                Render(cam, Path.Combine(outDir, "68-creature-giant.png"));
                game.cam.follow = true; game.cam.Snap();
            }
            Run(2f);
            Expect("and hits very hard", p.health < 1f - Wildlife.GiantDamage * 0.9f || game.deaths > 1);
            int hits = 0;
            for (int i = 0; i < 200 && giant.Awake; i++) { p.health = 1f; Bite(giant); hits++; }
            Expect($"a giant takes many hits ({hits}) and gives 155 XP and a part", hits >= 15 && !giant.Awake && game.xp == xp0 + Brain.GiantXp && game.unlocked.Count == unlocked0 + 1);
            Run(Wildlife.GiantBackAfter + 1f);
            Expect("a beaten giant comes back after a few minutes", giant.Awake && giant.health >= giant.maxHealth);

            Debug.Log("[Spork] creature fighting check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: making friends. 1, 2 or 3 next to a creature starts it; it does moves and a right copy fills the
        /// friendship bar, a wrong key or a miss lowers it; good parts fill it faster; a full bar makes a friend (XP), the
        /// whole nest makes the species a friend (XP and a part); friends can't be fought; giants and fought species
        /// won't; walking away loses its interest for a while; a fierce nest lets you be while you make friends.
        /// Picture 65.
        [MenuItem("Spork/Check Creature Social")]
        public static void CheckCreatureSocial()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenCreatureStage();
            var p = game.player;
            var wild = game.wild;
            var social = game.social;
            const float dt = 1f / 30f;
            void Run(float seconds) { for (float t = 0f; t < seconds; t += dt) game.Step(dt); }
            void Stand(Vector3 at, float yaw = 0f)
            {
                p.transform.SetPositionAndRotation(new Vector3(at.x, Island.Height(at.x, at.z), at.z), Quaternion.Euler(0f, yaw, 0f));
                p.velocity = Vector3.zero; p.move = Vector2.zero; p.grounded = true; p.sprintHeld = false;
                game.cam.yaw = yaw; game.cam.Snap();
            }
            void FaceUp(WildCreature w)
            {
                var dir = (p.transform.position - w.Position); dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
                var at = w.Position + dir.normalized * (w.Radius + p.Radius + 0.5f);
                Stand(at, Quaternion.LookRotation(-dir.normalized).eulerAngles.y);
            }
            void Press(SocialMove m) { p.movePressed = m; game.Step(dt); }
            void WaitAsk() { for (int i = 0; i < 150 && social.Active && social.asked == SocialMove.None; i++) game.Step(dt); }
            SocialMove Wrong(SocialMove m) => m == SocialMove.Sing ? SocialMove.Pose : SocialMove.Sing;
            // No mouth (it eats nothing, so only making friends gives XP); every place counts as found already.
            var plain = CreatureDesign.Starter();
            plain.parts.RemoveAll(x => CreaturePartCatalog.Get(x.id)?.group == CreaturePartGroup.Mouth || CreaturePartCatalog.Get(x.id)?.group == CreaturePartGroup.Social);
            p.Apply(plain);
            foreach (var pl in game.island.places) game.found.Add(pl.name);

            var nest = wild.nests.First(n => n.entry.kind == CreatureKind.Calm);
            var w = nest.members[0];
            FaceUp(w);
            game.Step(dt);
            Expect("next to a creature the hint offers making friends", game.hud.Hint.Contains("1, 2, 3: make friends"));
            Press(SocialMove.Dance);
            Expect("pressing a move key next to it starts making friends: it stops and the friendship bar shows",
                social.Active && social.with == w && w.state == WildCreature.State.Social && game.hud.FriendShowing && game.hud.FriendBar > 0.2f);
            Expect("your creature acts out the move you pressed", p.body.move == (int)SocialMove.Dance);
            WaitAsk();
            Expect("then it does a move for you to copy, with its key and a ring", social.asked != SocialMove.None && w.body.move == (int)social.asked
                && game.hud.Asking.Contains("Press " + (int)social.asked) && social.RingLeft > 0.9f);
            float b0 = social.bar;
            var a0 = social.asked;
            Press(a0);
            Expect("a right copy fills the bar", Mathf.Abs(social.bar - (b0 + Friendship.Gain(p.stats, a0))) < 0.001f);
            WaitAsk();
            float b1 = social.bar;
            Press(Wrong(social.asked));
            Expect("a wrong key lowers it", Mathf.Abs(social.bar - (b1 - Friendship.WrongLoss)) < 0.001f);
            WaitAsk();
            float b2 = social.bar;
            Run(Friendship.Window + 0.1f);
            Expect("missing the ring lowers it too", social.bar < b2 - Friendship.MissLoss + 0.001f);

            // Good parts fill it faster.
            var crest = CreatureDesign.Starter(); crest.Add("crest", 0.8f, 0f);
            var song = CreatureDesign.Starter(); song.parts.RemoveAll(x => x.id == "snout_land"); song.Add("beak_song", 1f, 0f);
            Expect("a crest fills Pose faster, a singing mouth fills Sing faster",
                Friendship.Gain(CreatureStats.From(crest), SocialMove.Pose) > Friendship.Gain(p.stats, SocialMove.Pose) + 0.05f
                && Friendship.Gain(CreatureStats.From(song), SocialMove.Sing) > Friendship.Gain(p.stats, SocialMove.Sing) + 0.05f);

            // Filling it: a friend.
            int xp0 = game.xp;
            for (int i = 0; i < 20 && social.Active; i++) { WaitAsk(); if (social.Active) Press(social.asked); }
            Expect("a full bar makes a friend: 20 XP", w.friend && !social.Active && game.xp == xp0 + Brain.FriendXp && game.hud.LastToast.Contains("your friend"));
            game.Step(dt);
            Expect("next to your new friend the hint offers to invite it to your pack", game.hud.Hint.Contains("E: invite the " + w.Name));
            float h0 = w.health;
            p.bitePressed = true;
            Run(0.5f);
            Expect("friends can't be fought", Mathf.Approximately(w.health, h0) && wild.InReach(p) == null && w.state != WildCreature.State.Chase);

            // The whole nest.
            xp0 = game.xp;
            int unlocked0 = game.unlocked.Count;
            foreach (var m in nest.members.Where(m => !m.friend).ToList())
            {
                FaceUp(m);
                Press(SocialMove.Sing);
                for (int i = 0; i < 25 && social.Active; i++) { WaitAsk(); if (social.Active) Press(social.asked); }
            }
            int more = nest.members.Count - 1;
            Expect($"every creature at the nest a friend: the whole species is (xp +{game.xp - xp0}, parts +{game.unlocked.Count - unlocked0})",
                nest.befriended && game.xp == xp0 + more * Brain.FriendXp + Brain.SpeciesFriendXp && game.unlocked.Count == unlocked0 + 1 && game.hud.LastToast.Contains("whole"));

            // Giants won't.
            var giant = wild.giants[0];
            FaceUp(giant);
            Press(SocialMove.Pose);
            Expect("giants can't be befriended", !social.Active && game.hud.LastToast.Contains("Giants"));
            Stand(Spork.CreatureStage.CreatureStageGame.NestFront);
            Run(0.5f);
            giant.state = WildCreature.State.Wander; giant.angry = false;

            // A species you've fought won't.
            var other = wild.nests.First(n => n.entry.kind == CreatureKind.Calm && n != nest);
            p.health = 1f;
            FaceUp(other.members[0]);
            p.bitePressed = true;
            Run(0.5f);
            FaceUp(other.members[1]);
            Press(SocialMove.Sing);
            Expect("a species you've fought won't make friends", other.fought && !social.Active && game.hud.LastToast.Contains("fought"));
            Stand(Spork.CreatureStage.CreatureStageGame.NestFront);
            Run(0.5f);

            // Walking away.
            var third = wild.nests.First(n => n.entry.kind == CreatureKind.Calm && n != nest && n != other);
            var t3 = third.members[0];
            FaceUp(t3);
            Press(SocialMove.Dance);
            Expect("(started with another)", social.Active && social.with == t3);
            Stand(t3.Position + new Vector3(Friendship.WalkAway + 6f, 0f, 0f));
            game.Step(dt);
            Expect("walking away makes it lose interest", !social.Active && game.hud.LastToast.Contains("lost interest") && t3.state != WildCreature.State.Social);
            FaceUp(t3);
            Press(SocialMove.Dance);
            Expect("and it won't try again for a while", !social.Active && game.hud.LastToast.Contains("isn't interested"));

            // A fierce nest lets you be while you make friends with one of them.
            var fierce = wild.nests.First(n => n.entry.kind == CreatureKind.Fierce && !n.fought);
            var f0 = fierce.members.OrderBy(m => (m.Position - fierce.at).sqrMagnitude).First();
            Stand(fierce.at + (f0.Position - fierce.at).normalized * 30f);
            Run(0.3f);
            FaceUp(f0);
            Press(SocialMove.Pose);
            bool began = social.Active && social.with == f0;
            p.health = 1f;
            WaitAsk();
            Run(1.5f);
            Expect($"a fierce guard calms down when you do a move, and its nest leaves you be while you make friends (began {began})", began && fierce.members.All(m => m.state != WildCreature.State.Chase) && p.health > 0.99f);

            // Picture: in the middle of making friends.
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            WaitAsk();
            Run(0.4f);
            var cam = game.cam.Cam;
            var mid = (f0.Position + p.transform.position) * 0.5f;
            var across = Vector3.Cross(Vector3.up, (f0.Position - p.transform.position).normalized);
            game.cam.follow = false;
            // The first angle from the side with nothing (a rock, a tree, a hill) in the way.
            var camAt = mid + across * 6f + Vector3.up * 2.2f;
            foreach (float turn in new[] { 0f, 180f, 35f, -35f, 145f, -145f, 70f, -70f })
            {
                var tryAt = mid + Quaternion.Euler(0f, turn, 0f) * across * 6f + Vector3.up * 2.2f;
                bool clear = true;
                for (float k = 0.1f; k < 0.95f; k += 0.05f)
                    if (game.island.Blocked(Vector3.Lerp(tryAt, mid + Vector3.up * 0.5f, k), 0.3f)) { clear = false; break; }
                if (clear) { camAt = tryAt; break; }
            }
            cam.transform.position = camAt;
            cam.transform.LookAt(mid + Vector3.up * 0.5f);
            Render(cam, Path.Combine(outDir, "65-creature-social.png"));
            game.cam.follow = true;

            Debug.Log("[Spork] creature social check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the pack. E next to a friend invites it (only friends, at most 3); the pack follows the player and catches
        /// up; it attacks what the player attacks; a chasing creature bites the nearest pack friend; a beaten pack friend
        /// leaves the pack and goes home, still a friend; E sends a friend home; the pack helps make friends. Picture 67.
        [MenuItem("Spork/Check Creature Pack")]
        public static void CheckCreaturePack()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenCreatureStage();
            var p = game.player;
            var wild = game.wild;
            const float dt = 1f / 30f;
            void Run(float seconds) { for (float t = 0f; t < seconds; t += dt) game.Step(dt); }
            void Stand(Vector3 at, float yaw = 0f)
            {
                p.transform.SetPositionAndRotation(new Vector3(at.x, Island.Height(at.x, at.z), at.z), Quaternion.Euler(0f, yaw, 0f));
                p.velocity = Vector3.zero; p.move = Vector2.zero; p.grounded = true; p.sprintHeld = false;
                game.cam.yaw = yaw; game.cam.Snap();
            }
            void FaceUp(WildCreature w)
            {
                var dir = (p.transform.position - w.Position); dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
                var at = w.Position + dir.normalized * (w.Radius + p.Radius + 0.5f);
                Stand(at, Quaternion.LookRotation(-dir.normalized).eulerAngles.y);
            }
            void PressE() { p.usePressed = true; game.Step(dt); }
            foreach (var pl in game.island.places) game.found.Add(pl.name);
            var plain = CreatureDesign.Starter();
            plain.parts.RemoveAll(x => CreaturePartCatalog.Get(x.id)?.group == CreaturePartGroup.Mouth);
            p.Apply(plain);

            // Friends to invite (making friends is checked in CheckCreatureSocial).
            var home = wild.nests.First(n => n.entry.kind == CreatureKind.Calm && n.members.Count >= 4);
            var stranger = home.members[3];
            FaceUp(stranger);
            PressE();
            Expect("E next to a creature that isn't your friend does nothing", wild.pack.Count == 0 && !stranger.inPack);
            for (int i = 0; i < 4; i++) home.members[i].friend = true;
            FaceUp(home.members[0]);
            game.Step(dt);
            Expect("next to a friend the hint offers to invite it", game.hud.Hint.Contains("E: invite"));
            for (int i = 0; i < 3; i++) { FaceUp(home.members[i]); PressE(); }
            Expect("E invites friends to the pack: 3 of them", wild.pack.Count == 3 && home.members.Take(3).All(m => m.inPack) && game.hud.PackLabel.Contains("3/3"));
            FaceUp(home.members[3]);
            PressE();
            Expect("a 4th is refused: the pack is full", wild.pack.Count == 3 && !home.members[3].inPack && game.hud.LastToast.Contains("full"));

            // Following.
            var start = p.transform.position;
            p.move = new Vector2(0f, 1f);
            Run(6f);
            p.move = Vector2.zero;
            Run(2f);
            float walked = (p.transform.position - start).magnitude;
            Expect($"the pack follows you (you walked {walked:0} m)", walked > 15f && wild.pack.All(m => (m.Position - p.transform.position).magnitude < 8f));
            Stand(Spork.CreatureStage.CreatureStageGame.NestFront);
            Run(0.5f);
            Expect("left far behind, it catches up at once", wild.pack.All(m => (m.Position - p.transform.position).magnitude < 8f));

            // Helping in a fight: what you bite, the pack bites too.
            var foeNest = wild.nests.First(n => n.entry.kind == CreatureKind.Calm && n != home);
            var foe = foeNest.members[0];
            foe.maxHealth = foe.health = 40f;
            FaceUp(foe);
            Run(0.5f);
            p.bitePressed = true;
            game.Step(dt);
            float afterMine = foe.health;
            Run(4f);
            Expect("the pack attacks what you attack", wild.packTarget == foe && foe.health < afterMine - 1f);
            foe.maxHealth = foe.health = Wildlife.BaseHealth * foe.size;

            // Making friends with one the pack was after: the pack leaves it alone.
            var maybe = wild.nests.First(n => n != home && n != foeNest && !n.fought && n.members.Count > 0).members[0];
            FaceUp(maybe);
            maybe.state = WildCreature.State.Wander;
            wild.packTarget = maybe;
            float unhurt = maybe.health;
            p.movePressed = SocialMove.Dance;
            game.Step(dt);
            bool making = game.social.Active && game.social.with == maybe;
            Run(1.5f);
            Expect("the pack stops attacking a creature you start making friends with", making && wild.packTarget != maybe && maybe.health >= unhurt);
            if (game.social.Active) game.EndSocial();
            maybe.state = WildCreature.State.Wander;

            // A chasing creature bites the nearest pack friend; beaten, it goes home.
            var m0 = wild.pack[0];
            int xp0 = game.xp;
            m0.health = 0.01f;
            wild.HurtPackFriend(m0, foe);
            Expect("a beaten pack friend leaves the pack and falls over (no XP for that)", !m0.inPack && wild.pack.Count == 2 && m0.state == WildCreature.State.Beaten && game.xp == xp0
                && game.hud.LastToast.Contains("went home"));
            Stand(Spork.CreatureStage.CreatureStageGame.NestFront);
            Run(Wildlife.GetUpAfter + 1f);
            Expect("later it's back at its nest, still your friend", m0.Awake && m0.friend && (m0.Position - home.at).magnitude < 8f && m0.health >= m0.maxHealth);
            var giant = wild.giants[0];
            var m1 = wild.pack[0];
            Stand(giant.Position + new Vector3(Wildlife.GiantNotice * 0.6f, 0f, 0f), -90f);
            m1.transform.position = giant.Position + new Vector3(giant.Radius + m1.Radius + 0.3f, 0f, 0f);
            p.health = 1f;
            float h1 = m1.health;
            Run(1.5f);
            Expect("a chasing giant bites the pack friend nearer to it", m1.health < h1 || !m1.inPack);
            Stand(Spork.CreatureStage.CreatureStageGame.NestFront);
            Run(0.5f);
            giant.state = WildCreature.State.Wander; giant.angry = false;

            // Sending one home.
            var m2 = wild.pack.Last();
            FaceUp(m2);
            game.Step(dt);
            Expect("next to a pack friend the hint offers to send it home", game.hud.Hint.Contains("send the"));
            int before = wild.pack.Count;
            PressE();
            Expect("E sends it home", !m2.inPack && wild.pack.Count == before - 1);
            FaceUp(m0);
            PressE();
            Expect("a friend that went home can be invited again", m0.inPack);

            // The pack helps make friends.
            Expect("each pack friend makes a right copy fill more", Friendship.Gain(p.stats, SocialMove.Dance, 2) > Friendship.Gain(p.stats, SocialMove.Dance, 0) + 0.05f);

            // Picture: out walking with the pack.
            while (wild.pack.Count < 3)
            {
                var spare = home.members.First(m => !m.inPack && m.Awake);
                FaceUp(spare);
                PressE();
            }
            Stand(Spork.CreatureStage.CreatureStageGame.NestFront + new Vector3(0f, 0f, 20f), 20f);
            p.move = new Vector2(0f, 1f);
            Run(3f);
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            // In front of the player, looking back at it and the pack behind it.
            var fwd = Vector3.ProjectOnPlane(p.transform.forward, Vector3.up).normalized;
            var side = Vector3.Cross(Vector3.up, fwd);
            game.cam.follow = false;
            var look = p.transform.position - fwd * 2.5f + Vector3.up * 0.4f;
            var camPos = p.transform.position + fwd * 9f + side * 3f + Vector3.up * 3.5f;
            foreach (float turn in new[] { 0f, 30f, -30f, 60f, -60f, 90f, -90f })
            {
                var tryAt = look + Quaternion.Euler(0f, turn, 0f) * (fwd * 11.5f + side * 3f) + Vector3.up * 3.1f;
                bool clear = true;
                for (float k = 0.05f; k < 0.95f; k += 0.04f)
                    if (game.island.Blocked(Vector3.Lerp(tryAt, look, k), 0.6f)) { clear = false; break; }
                if (clear) { camPos = tryAt; break; }
            }
            game.cam.Cam.transform.position = camPos;
            game.cam.Cam.transform.LookAt(look);
            Render(game.cam.Cam, Path.Combine(outDir, "67-creature-pack.png"));
            game.cam.follow = true;
            p.move = Vector2.zero;

            Debug.Log("[Spork] creature pack check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: bone piles and the home nest. Holding E at a pile digs it (a new part, once; DNA when every part is found);
        /// E at the nest calls a mate that walks in, lays an egg in the nest, and the editor opens; Walk! hatches the new
        /// creature at the egg. Pictures 69 (bones) and 70 (the mate coming to the nest).
        [MenuItem("Spork/Check Creature Nest")]
        public static void CheckCreatureNest()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenCreatureStage();
            var p = game.player;
            var bones = game.bones;
            const float dt = 1f / 30f;
            void Run(float seconds) { for (float t = 0f; t < seconds; t += dt) game.Step(dt); }
            void Stand(Vector3 at, float yaw = 0f)
            {
                p.transform.SetPositionAndRotation(new Vector3(at.x, Island.Height(at.x, at.z), at.z), Quaternion.Euler(0f, yaw, 0f));
                p.velocity = Vector3.zero; p.move = Vector2.zero; p.grounded = true; p.sprintHeld = false; p.useHeld = false;
                game.cam.yaw = yaw; game.cam.Snap();
            }
            foreach (var pl in game.island.places) game.found.Add(pl.name);
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);

            // The piles.
            var piles = bones.piles;
            bool apart = true, onLand = true;
            for (int i = 0; i < piles.Count; i++)
            {
                if (Island.Height(piles[i].at.x, piles[i].at.z) < Island.WaterY(piles[i].at.x, piles[i].at.z) + 1f) onLand = false;
                for (int j = i + 1; j < piles.Count; j++) if ((piles[i].at - piles[j].at).magnitude < BonePiles.Gap) apart = false;
            }
            Expect($"{BonePiles.Count} bone piles, spread apart, on dry land ({piles.Count})", piles.Count == BonePiles.Count && apart && onLand);
            Expect("bone piles are in every area", System.Enum.GetValues(typeof(Area)).Cast<Area>().All(a => piles.Any(x => Island.AreaAt(x.at.x, x.at.z) == a)));

            // Digging.
            var pile = piles[0];
            Stand(pile.at + new Vector3(0f, 0f, -(p.Radius + 0.6f)));
            game.Step(dt);
            Expect("next to a bone pile the hint says to hold E", game.hud.Hint.Contains("Hold E"));
            int partsBefore = game.unlocked.Count;
            p.useHeld = true;
            Run(1f);
            p.useHeld = false;
            game.Step(dt);
            Expect("letting go halfway stops the dig (nothing found)", !pile.dug && game.unlocked.Count == partsBefore && bones.progress == 0f);
            p.useHeld = true;
            Run(BonePiles.DigTime * 0.5f);
            Expect("while digging the hint shows how far through", game.hud.Hint.Contains("Digging"));
            Run(BonePiles.DigTime * 0.5f + 0.2f);
            p.useHeld = false;
            Expect("holding E for 2 seconds digs the pile and finds a new part", pile.dug && game.unlocked.Count == partsBefore + 1 && game.hud.LastToast.Contains("new part"));
            Expect("and the pile is gone", !pile.model.gameObject.activeInHierarchy && piles.Where(x => !x.dug).All(x => x.model.gameObject.activeInHierarchy));
            p.useHeld = true;
            Run(BonePiles.DigTime + 0.5f);
            p.useHeld = false;
            Expect("a dug pile can't be dug again", game.unlocked.Count == partsBefore + 1 && bones.InReach(p.transform.position, p.Radius) == null);
            foreach (var d in CreaturePartCatalog.All) if (!d.devOnly) game.unlocked.Add(d.id);
            var pile2 = piles[1];
            Stand(pile2.at + new Vector3(0f, 0f, -(p.Radius + 0.6f)));
            int dna0 = game.dna;
            p.useHeld = true;
            Run(BonePiles.DigTime + 0.3f);
            p.useHeld = false;
            Expect("with every part found, a pile gives DNA", pile2.dug && game.dna == dna0 + BonePiles.DnaInstead);

            // Picture: at a bone pile.
            var pile3 = piles[2];
            Stand(pile3.at + new Vector3(-(p.Radius + 2f), 0f, -(p.Radius + 1.5f)), 45f);
            game.Step(dt);
            game.cam.follow = false;
            var look = pile3.at + Vector3.up * 0.4f;
            game.cam.Cam.transform.position = look + new Vector3(4f, 2.6f, -5f);
            game.cam.Cam.transform.LookAt(look);
            Render(game.cam.Cam, Path.Combine(outDir, "69-creature-bones.png"));
            game.cam.follow = true;

            // The nest.
            Stand(LandMating.NestAt + new Vector3(0f, 0f, 30f));
            p.usePressed = true; game.Step(dt);
            Expect("E away from the nest doesn't call a mate", !game.mating.Active);
            Stand(LandMating.NestAt + new Vector3(0f, 0f, 2f));
            game.Step(dt);
            Expect("at the nest the hint says E calls a mate", game.hud.Hint.Contains("call a mate"));
            p.usePressed = true; game.Step(dt);
            Expect("E at the nest calls a mate, with hearts over its head", game.mating.phase == LandMating.Phase.Approach && game.mating.mate != null && game.mating.hearts.Count == LandMating.Hearts);
            float startGap = (game.mating.mate.position - p.transform.position).magnitude;
            Run(2.5f);
            // Picture: the mate walking in.
            game.cam.follow = false;
            var mid = Vector3.Lerp(p.transform.position, game.mating.mate.position, 0.5f) + Vector3.up * 0.6f;
            var across = Vector3.Cross(Vector3.up, (game.mating.mate.position - p.transform.position).normalized);
            var toMate = game.mating.mate.position - LandMating.NestAt; toMate.y = 0f; toMate.Normalize();
            game.cam.Cam.transform.position = LandMating.NestAt - toMate * 7f + across * 2.5f + Vector3.up * 4f;
            game.cam.Cam.transform.LookAt(Vector3.Lerp(LandMating.NestAt, game.mating.mate.position, 0.45f));
            Render(game.cam.Cam, Path.Combine(outDir, "70-creature-nest.png"));
            var mh = game.mating.mate;
            var headAt = mh.position + Vector3.up * (game.mating.mateBody.Height * mh.localScale.y + 0.5f);
            game.cam.Cam.transform.position = headAt + mh.forward * 2.6f + mh.right * 1.2f + Vector3.up * 0.5f;
            game.cam.Cam.transform.LookAt(headAt - Vector3.up * 0.3f);
            Render(game.cam.Cam, Path.Combine(outDir, "70b-creature-hearts.png"));
            game.cam.follow = true;
            float gap = game.mating.mate != null ? (game.mating.mate.position - p.transform.position).magnitude : 0f;
            Expect($"the mate walks toward you ({startGap:0} m -> {gap:0} m)", gap < startGap - 5f);
            for (float t = 0f; t < 30f && game.mode == CreatureStageGame.Mode.Walking; t += dt) game.Step(dt);
            Expect("when it reaches you it lays an egg in the nest", game.mating.egg != null && (game.mating.egg.position - LandMating.NestAt).magnitude < 1.5f && game.mode == CreatureStageGame.Mode.Transition);
            for (float t = 0f; t < 6f && game.mode == CreatureStageGame.Mode.Transition; t += dt) game.Step(dt);
            Expect("then the creature editor opens", game.mode == CreatureStageGame.Mode.Editing && game.editor.IsOpen && game.mating.mate == null);
            game.editor.Close();
            Expect("Walk! hatches the new creature from the egg at the nest", game.mode == CreatureStageGame.Mode.Walking && !game.editor.IsOpen && game.mating.egg == null && !game.mating.Active
                && (p.transform.position - LandMating.NestAt).magnitude < 2f && game.hud.LastToast.Contains("hatched"));

            // A mate that's coming is called off if you're beaten.
            p.usePressed = true; game.Step(dt);
            bool coming = game.mating.Active;
            int dnaBefore = game.dna;
            game.Die();
            Expect("being beaten calls the mate off and wakes you at the nest, a tenth of the DNA lost", coming && !game.mating.Active && game.mating.mate == null
                && (p.transform.position - Spork.CreatureStage.CreatureStageGame.NestFront).magnitude < 1f && game.dna == dnaBefore - Mathf.CeilToInt(dnaBefore * Spork.CreatureStage.CreatureStageGame.DeathDnaLoss));

            Debug.Log("[Spork] creature nest check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: Save in the pause menu writes the creature stage; Continue on the main menu opens it again and carries
        /// on: the same creature, DNA, XP, parts, places, friends, beaten species, dug bone piles, pack and spot.
        [MenuItem("Spork/Check Creature Save")]
        public static void CheckCreatureSave()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            Spork.Gameplay.SaveGame.pathOverride = TestSavePath(true);
            var game = OpenCreatureStage();
            var wild = game.wild;
            var p = game.player;
            game.design.name = "Saved Stomper";
            game.dna = 123;
            game.AddXp(240);
            game.unlocked.Add("spikes_back");
            game.found.Add("the lake");
            var friendNest = wild.nests.First(n => n.entry.kind == CreatureKind.Calm && n.members.Count >= 3);
            foreach (var m in friendNest.members) m.friend = true;
            friendNest.befriended = true;
            var beatNest = wild.nests.First(n => n != friendNest && n.entry.kind != CreatureKind.Giant);
            beatNest.fought = true;
            beatNest.beaten = true;
            foreach (var m in beatNest.members) m.beatenOnce = true;
            int beatIndex = wild.nests.IndexOf(beatNest), friendIndex = wild.nests.IndexOf(friendNest);
            game.bones.MarkDug(game.bones.piles[3]);
            var spot = friendNest.at + new Vector3(6f, 0f, 2f);
            spot.y = Island.Height(spot.x, spot.z);
            p.transform.SetPositionAndRotation(spot, Quaternion.Euler(0f, 75f, 0f));
            wild.Invite(friendNest.members[0]);
            wild.Invite(friendNest.members[1]);
            p.health = 0.6f;
            p.hunger = 0.45f;

            game.pause.Open();
            Expect("the pause menu has a Save button in the creature stage", game.pause.saveButton != null);
            game.pause.saveButton.onClick.Invoke();
            Expect("Save writes the game and says so", File.Exists(Spork.Gameplay.SaveGame.FilePath) && game.pause.savedText.text == "Game saved!");
            game.pause.Close();
            var saved = Spork.Gameplay.SaveGame.Read();
            Expect("the save says it's the creature stage", saved != null && saved.stage == Spork.Gameplay.StageHandoff.CreatureScene && saved.creature != null);

            // Continue on the main menu.
            ReleaseUiInput();
            EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
            var menu = Object.FindAnyObjectByType<Spork.Menu.MainMenu>();
            menu.Build();
            bool on = menu.continueGame.interactable;
            menu.continueGame.onClick.Invoke();
            Expect("Continue opens the creature stage", on && Spork.Menu.MainMenu.LastLoad == Spork.Gameplay.StageHandoff.CreatureScene);

            ReleaseUiInput();
            EditorSceneManager.OpenScene(CreatureScenePath, OpenSceneMode.Single);
            var again = Object.FindAnyObjectByType<CreatureStageGame>();
            typeof(CreatureStageGame).GetMethod("Start", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).Invoke(again, null);
            again.player.scripted = true;
            var w2 = again.wild;
            Debug.Log($"[Spork] creature stage from the save: {again.design.name}, DNA {again.dna}, XP {again.xp}, mode {again.mode}, pack {w2.pack.Count}");
            Expect("it carries on walking with the same creature, DNA and XP, just as strong and no bigger", again.mode == CreatureStageGame.Mode.Walking && !again.editor.IsOpen && again.design.name == "Saved Stomper"
                && again.dna == 123 && again.xp == 240 && Mathf.Approximately(again.player.power, Brain.PowerAt(240)) && again.player.transform.localScale == Vector3.one);
            Expect("found parts and places come back", again.unlocked.Contains("spikes_back") && again.found.Contains("the lake"));
            var fn = w2.nests[friendIndex];
            Expect("friends and the befriended species come back", fn.members.All(m => m.friend) && fn.befriended);
            var bn = w2.nests[beatIndex];
            Expect("the beaten species stays beaten, its nest empty", bn.beaten && bn.fought && bn.members.All(m => m.gone && m.beatenOnce));
            Expect("dug bone piles stay dug", again.bones.piles[3].dug && again.bones.piles.Count(x => x.dug) == 1 && !again.bones.piles[3].model.gameObject.activeSelf);
            Expect("the belly is as full as it was, and the free parts are there", Mathf.Approximately(again.player.hunger, 0.45f) && CreaturePartCatalog.Starters.All(d => again.unlocked.Contains(d.id)));
            Expect("a save from before there was hunger starts with a full belly", JsonUtility.FromJson<Spork.Gameplay.SaveData>("{\"xp\":3}").hunger == 1f);
            Expect("the pack comes back, next to you", w2.pack.Count == 2 && w2.pack.All(m => (m.Position - again.player.transform.position).magnitude < 8f));
            Expect("you stand where you saved, with the same health", (again.player.transform.position - spot).magnitude < 0.5f && Mathf.Abs(again.player.transform.eulerAngles.y - 75f) < 1f
                && Mathf.Approximately(again.player.health, 0.6f) && again.hud.LastToast.Contains("Welcome back"));
            Spork.Gameplay.SaveGame.pathOverride = null;
            Debug.Log("[Spork] creature save check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: each arrival in the creature stage is on another island, with all its key features and creatures; a saved
        /// game goes back to its own. Pictures 85 (three islands from above).
        [MenuItem("Spork/Check New Islands")]
        public static void CheckNewIslands()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            Spork.Gameplay.SaveGame.pathOverride = TestSavePath(true);
            CreatureStageGame Open()
            {
                ReleaseUiInput();
                EditorSceneManager.OpenScene(CreatureScenePath, OpenSceneMode.Single);
                return Object.FindAnyObjectByType<CreatureStageGame>();
            }
            void Begin(CreatureStageGame g) => typeof(CreatureStageGame).GetMethod("Start", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).Invoke(g, null);
            Island.Use(0);
            Debug.Log("[Spork] the first island: " + (Island.Whole(out var lacks) ? "whole" : "lacks " + lacks));

            // How often a random island is whole, and how long finding one takes.
            var why = new Dictionary<string, int>();
            for (int i = 1; i <= 60; i++) { Island.Use(i * 7717); Island.Whole(out var m); why[m] = why.TryGetValue(m, out int c) ? c + 1 : 1; }
            Debug.Log("[Spork] of 60 random islands: " + string.Join(", ", why.Select(k => (k.Key == "" ? "whole" : "lacks " + k.Key) + " " + k.Value)));
            // (On these two a bit of hill in the lake made it shallow.)
            foreach (int map in new[] { 521552365, 1711009187 })
            {
                Island.Use(map);
                Expect($"island {map}, whose lake is too shallow, isn't used", !Island.Whole(out var lack) && lack == "a deep lake");
            }
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var picked = Enumerable.Range(0, 8).Select(_ => Island.UseNew()).ToList();
            Debug.Log($"[Spork] finding a new island takes {watch.ElapsedMilliseconds / 8} ms on average");
            Expect("a new island is found every time, always another one, without much of a wait", picked.All(x => x != 0) && picked.Distinct().Count() == 8 && watch.ElapsedMilliseconds / 8 < 1500);

            // Arriving in the stage three times: another island each time, with everything on it.
            var shapes = new List<string>();
            int nests0 = 0;
            for (int k = 0; k < 4; k++)
            {
                var g = Open();
                if (k == 0) g.BuildWorld(); else Begin(g);
                if (k > 0) g.editor.Close();
                if (k == 0) { nests0 = g.wild.nests.Count; continue; }
                Expect($"island {k} ({Island.Map}) has its key features, all reachable on foot", Island.Map != 0 && Island.Whole(out _));
                var trees = g.island.obstacles.Where(o => o.tree).ToList();
                var hill = Island.HighestPoint;
                Debug.Log($"[Spork] island {k}: nest {Island.NestSpot}, lake {Island.LakeSpot}, hilltop {hill}, {trees.Count} trees, {g.wild.nests.Count} nests, {g.wild.giants.Count} giants, {g.bones.piles.Count} bone piles, {g.food.bushes.Count} bushes");
                Expect("it has its trees, fruit, bushes, rocks and bone piles", trees.Count(o => o.kind == 0) >= 45 && trees.Count(o => o.kind == 1) > 300 && trees.Count(o => o.kind == 2) >= 40 && g.food.trees.Count > 80
                    && g.food.bushes.Count >= LandFood.BushCount * 0.9f && g.island.obstacles.Count(o => !o.tree) > 30 && g.bones.piles.Count == BonePiles.Count);
                Expect("every kind of creature lives there, and both giants", g.wild.nests.Count == nests0 && g.wild.giants.Count == 2 && g.wild.nests.Select(n => Island.AreaAt(n.at.x, n.at.z)).Distinct().Count() == 3);
                Expect("you start by your nest on the purple beach", (new Vector2(g.player.transform.position.x, g.player.transform.position.z) - Island.NestSpot).magnitude < 12f
                    && Island.AreaAt(Island.NestSpot.x, Island.NestSpot.y) == Area.Beach && !g.island.InObstacle(g.player.transform.position, g.player.Radius, out _));
                Expect("the places to find are where they should be", g.island.places.Count == 5 && Island.AreaAt(g.island.places[1].at.x, g.island.places[1].at.z) == Area.Forest
                    && Island.AreaAt(g.island.places[2].at.x, g.island.places[2].at.z) == Area.Hills && Island.Depth(Island.LakeSpot.x, Island.LakeSpot.y) > 1.5f);
                shapes.Add($"{Island.NestSpot} {Island.LakeSpot} {hill} {trees[0].at}");
                // From high above, to see the whole island.
                g.cam.follow = false;
                bool fog = RenderSettings.fog;
                RenderSettings.fog = false;
                g.hud.Show(false);
                var c = g.cam.Cam;
                float far = c.farClipPlane;
                c.farClipPlane = 1500f;
                c.transform.SetPositionAndRotation(new Vector3(0f, 430f, -330f), Quaternion.Euler(54f, 0f, 0f));
                Render(c, Path.GetFullPath($"Logs/previews/85-island-{k}.png"));
                c.farClipPlane = far;
                RenderSettings.fog = fog;
                if (k < 3) continue;

                // Saved and carried on: the same island, with the same things in the same places.
                int map = Island.Map;
                var nestAt = g.wild.nests.Select(n => n.at).ToList();
                var pileAt = g.bones.piles.Select(b => b.at).ToList();
                var bushAt = g.food.bushes.Select(b => b.at).ToList();
                var treeAt = trees.Select(o => o.at).ToList();
                g.Save();
                Island.Use(0);
                var saved = Spork.Gameplay.SaveGame.Read();
                ReleaseUiInput();
                EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
                var menu = Object.FindAnyObjectByType<Spork.Menu.MainMenu>();
                menu.Build();
                menu.continueGame.onClick.Invoke();
                var again = Open();
                Begin(again);
                Expect("Continue brings back the very same island", saved.map == map && Island.Map == map && again.wild.nests.Select(n => n.at).SequenceEqual(nestAt) && again.bones.piles.Select(b => b.at).SequenceEqual(pileAt)
                    && again.food.bushes.Select(b => b.at).SequenceEqual(bushAt) && again.island.obstacles.Where(o => o.tree).Select(o => o.at).SequenceEqual(treeAt));
            }
            Expect("the three islands are all different", shapes.Distinct().Count() == 3);
            Spork.Gameplay.SaveGame.pathOverride = null;
            Island.Use(0);
            Debug.Log("[Spork] new islands check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: filling the brain bar starts the hilltop ending: the creature on the hilltop with its pack round it, the
        /// camera rising, then night, lightning in a tree, and the burning branch in its mouth; then the creator's last visit,
        /// which goes on to the tribe stage. Pictures 71 to 71d.
        [MenuItem("Spork/Check Creature Ending")]
        public static void CheckCreatureEnding()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenCreatureStage();
            var wild = game.wild;
            var p = game.player;
            const float dt = 1f / 30f;
            var home = wild.nests.First(n => n.entry.kind == CreatureKind.Calm && n.members.Count >= 3);
            for (int i = 0; i < 3; i++) { home.members[i].friend = true; wild.Invite(home.members[i]); }
            game.AddXp(Brain.Total - Brain.PerSegment);
            Expect("all but one segment full: still walking", game.mode == CreatureStageGame.Mode.Walking && !game.ending.Active);
            game.dna = 77;
            game.AddXp(Brain.PerSegment);
            Expect("the last segment starts the ending", game.mode == CreatureStageGame.Mode.Ending && game.ending.Active);
            p.usePressed = true;
            for (float t = 0f; t < HilltopEnding.FirstFade + HilltopEnding.SceneTime * 0.6f; t += dt) game.Step(dt);
            var top = game.ending.Hilltop();
            Expect("the creature stands on the hilltop", (p.transform.position - top).magnitude < 0.5f);
            Expect("its pack gathers round it", wild.pack.Count == 3 && wild.pack.All(m => (m.Position - top).magnitude < HilltopEnding.PackRing + 3f));
            Expect("nothing else happens meanwhile (no hint, no mate, no pause)", !game.mating.Active && game.mode == CreatureStageGame.Mode.Ending);
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            Render(game.cam.Cam, Path.Combine(outDir, "71-creature-ending.png"));
            float camY = game.cam.Cam.transform.position.y;
            var end = game.ending;
            var cam = game.cam.Cam;
            void Until(System.Func<bool> done, float most) { for (float t = 0f; t < most && !done(); t += dt) game.Step(dt); }
            Until(() => end.phase == HilltopEnding.Phase.Night, 5f);
            Expect("the camera rises", end.phase == HilltopEnding.Phase.Night && cam.transform.position.y > camY);
            float light = cam.backgroundColor.grayscale;
            Until(() => end.phase == HilltopEnding.Phase.Strike, 5f);
            Expect("night falls", end.phase == HilltopEnding.Phase.Strike && cam.backgroundColor.grayscale < light * 0.5f);
            game.Step(0.05f);
            game.Step(0.05f);
            Render(cam, Path.Combine(outDir, "71b-lightning.png"));
            var bolt = end.transform.Find("lightning");
            var lamp = end.GetComponentInChildren<Light>();
            Expect("lightning hits a tree beside the creature", bolt != null && bolt.gameObject.activeSelf && (end.treeAt - top).magnitude < HilltopEnding.TreeAway + 2f && !game.island.InObstacle(end.treeAt, 1f, out _));
            bool OnScreen(Vector3 at) { var v = cam.WorldToViewportPoint(at); return v.z > 0f && v.x > 0.05f && v.x < 0.95f && v.y > 0.05f && v.y < 0.95f; }
            Until(() => end.phase == HilltopEnding.Phase.Take, 5f);
            Expect("the tree is on fire and lights up the night, and a burning branch lies in front of it", end.burning == 1f && lamp != null && lamp.intensity > 10f && Shader.GetGlobalColor("_SporkFireColor").r > 0.5f
                && !bolt.gameObject.activeSelf && end.fade.color.a < 0.01f && (end.branchAt - end.treeAt).magnitude < 3f);
            Expect("the creature and the tree are both in view", OnScreen(p.body.transform.position + Vector3.up) && OnScreen(end.treeAt + Vector3.up * 2f));
            // The ground between the creature and the tree is even enough to walk.
            float steepest = Enumerable.Range(1, 6).Select(k => Mathf.Abs(Island.Height(Mathf.Lerp(top.x, end.branchAt.x, k / 6f), Mathf.Lerp(top.z, end.branchAt.z, k / 6f)) - Island.Height(Mathf.Lerp(top.x, end.branchAt.x, (k - 1) / 6f), Mathf.Lerp(top.z, end.branchAt.z, (k - 1) / 6f)))).Max();
            Expect($"the way to the tree is even enough ({steepest:0.00} m at most in one step)", steepest < 0.7f);
            Until(() => end.holding, 8f);
            for (float t = 0f; t < 0.8f; t += dt) game.Step(dt);
            var branch = end.transform.Find("burning branch");
            Expect("the creature walks up and takes it in its mouth", end.holding && branch != null && (branch.position - p.body.MouthPoint).magnitude < 0.3f * p.size && (p.transform.position - end.branchAt).magnitude < 4f * p.size);
            Render(cam, Path.Combine(outDir, "71c-burning-branch.png"));

            Until(() => game.editor.IsOpen, 8f);
            var ed = game.editor;
            Expect("then the creature creator opens one last time, with the DNA and parts there are", ed.IsOpen && ed.LastTime && game.mode == CreatureStageGame.Mode.Editing && ed.budget == 77 && ed.unlocked.SetEquals(game.unlocked) && ed.working.name == game.design.name);
            Expect("it says what it is for, and its button lights the fire", ed.TopLine.gameObject.activeInHierarchy && ed.TopLine.text == "One last change. Your whole tribe will look like this."
                && ed.DoneButton.GetComponentInChildren<UnityEngine.UI.Text>().text == "Light the fire!");
            Expect("the fire and the night are gone from the screen meanwhile", !end.card.enabled && Shader.GetGlobalColor("_SporkFireColor").maxColorComponent == 0f && (Color)cam.backgroundColor == Island.Sky);
            ed.PlaceCamera();
            Spork.UI.UiKit.CaptureWith(ed.Canvas, cam);
            Render(cam, Path.Combine(outDir, "71d-last-visit.png"));
            Render(cam, Path.Combine(outDir, "71d-last-visit.png"));
            ed.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Spork.Gameplay.StageHandoff.TakeTribe();
            int loads = Spork.Menu.MainMenu.Loads;
            ed.DoneButton.onClick.Invoke();
            Expect("Light the fire! goes to the tribe stage", !ed.IsOpen && Spork.Menu.MainMenu.Loads == loads + 1 && Spork.Menu.MainMenu.LastLoad == Spork.Gameplay.StageHandoff.TribeScene && Spork.Gameplay.StageHandoff.TribeWaiting);
            Spork.Gameplay.StageHandoff.TakeTribe();

            // Holding a key skips to the creator, but not one that was still held from before.
            game = OpenCreatureStage();
            foreach (char ch in CreatureStageGame.FireCode) game.TypeForCheck(ch);
            Expect("typing gotribe goes to the hilltop too", game.mode == CreatureStageGame.Mode.Ending && Brain.Full(game.xp) && !game.book.IsOpen);
            for (float t = 0f; t < 3f; t += dt) game.ending.Step(dt, true);
            Expect("a key still held from before doesn't skip it", game.ending.phase == HilltopEnding.Phase.Scene);
            game.ending.Step(dt, false);
            for (float t = 0f; t < Spork.UI.HoldToSkip.Hold + 0.1f; t += dt) game.ending.Step(dt, true);
            Expect("holding one does", game.ending.phase == HilltopEnding.Phase.FadeOut);
            for (float t = 0f; t < HilltopEnding.LastFade + 0.1f; t += dt) game.ending.Step(dt, true);
            Expect("and the creator opens all the same", game.editor.IsOpen && game.editor.LastTime);
            game.editor.Close();
            Spork.Gameplay.StageHandoff.TakeTribe();
            game.OpenEditor();
            Expect("on any other visit the button says Walk! again", !game.editor.LastTime && game.editor.DoneButton.GetComponentInChildren<UnityEngine.UI.Text>().text == "Walk!" && !game.editor.TopLine.gameObject.activeSelf);
            Debug.Log("[Spork] creature ending check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the creature stage's picked sounds: a Soft pad with each step, a Hup! with each jump, and a Warm hum when a
        /// friend is made or a part is found.
        [MenuItem("Spork/Check Creature Sounds")]
        public static void CheckCreatureSounds()
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenCreatureStage();
            var p = game.player;
            var s = game.sounds;
            const float dt = 1f / 30f;
            void Run(float seconds) { for (float t = 0f; t < seconds; t += dt) game.Step(dt); }

            bool Good(List<AudioClip> clips, string name, int count, float shortest, float longest) => clips.Count == count && clips.All(c =>
            {
                var d = new float[c.samples];
                c.GetData(d, 0);
                float peak = d.Max(v => Mathf.Abs(v));
                return c.name.StartsWith(name) && c.length >= shortest && c.length <= longest && peak > 0.8f && peak <= 0.9f && Mathf.Abs(d[d.Length - 1]) < 0.02f;
            });
            Expect("the footstep is the picked Soft pad: short, clear and ending in silence", Good(s.step, "Soft pad", CreatureSounds.Versions, 0.1f, 0.25f));
            Expect("the jump is the picked Hup!", Good(s.jump, "Hup!", CreatureSounds.Versions, 0.15f, 0.25f));
            Expect("the bite is the picked Jaw snap", Good(s.bite, "Jaw snap", CreatureSounds.Versions, 0.05f, 0.2f));
            Expect("digging is the picked Scrape, longer and dampened, and lasts about as long as a dig", Good(s.dig, "Scrape, longer and dampened", 3, BonePiles.DigTime - 0.2f, BonePiles.DigTime));
            Expect("the mating call is the picked Gentle howl", Good(s.mate, "Gentle howl", 3, 2f, 2.2f));
            Expect("the stomach growl is the picked Single growl", Good(s.growl, "Single growl", 3, 1.25f, 1.35f));
            Expect("eating fruit is the picked apple crunch, 1.5 s, and quieter than a bite in a fight", Good(s.fruit, "Apple crunch", 1, 1.45f, 1.55f) && CreatureSounds.FruitVolume < CreatureSounds.BiteVolume * 0.5f);
            Expect("eating meat is the picked Juicy meat, 1.257 s, quieter than a bite in a fight", Good(s.meat, "Juicy meat", 1, 1.25f, 1.265f) && CreatureSounds.MeatVolume < CreatureSounds.BiteVolume);
            // Static is lots of high, fast wiggling: how fast the sound wiggles on the whole, as a pitch.
            float Wiggle(AudioClip c)
            {
                var d = new float[c.samples];
                c.GetData(d, 0);
                double step = 0, all = 1e-9;
                for (int i = 1; i < d.Length; i++) { step += (d[i] - d[i - 1]) * (d[i] - d[i - 1]); all += d[i] * d[i]; }
                return (float)System.Math.Sqrt(step / all) * c.frequency / (2f * Mathf.PI);
            }
            float fastest = s.growl.Max(Wiggle);
            Expect($"with no static in it ({fastest:0} Hz)", fastest < 700f);
            var tune = game.music;
            Expect("the music is the picked Meadow breeze, a 16 s loop with real sound in it", tune.clip.name.Contains("Meadow breeze") && Mathf.Abs(tune.clip.length - Spork.Menu.MenuSounds.TuneLength) < 0.05f && tune.source.loop && Loudness(tune.clip) > 0.02f);
            for (int i = 0; i < 40; i++) tune.Step(0.05f);
            Expect("it plays while walking, through the music volume", game.mode == CreatureStageGame.Mode.Walking && tune.level == 1f && Mathf.Abs(tune.source.volume - Spork.Menu.MenuSounds.LandMusicBase * Spork.Menu.GameSettings.Music) < 1e-3f);
            var was = game.mode;
            game.mode = CreatureStageGame.Mode.Editing;
            for (int i = 0; i < 40; i++) tune.Step(0.05f);
            Expect("and fades out in the creature editor", tune.level == 0f && tune.source.volume == 0f);
            game.mode = was;
            Expect("making a friend is the picked Warm hum", Good(s.friend, "Warm hum", 1, 0.9f, 1.2f));

            Run(1f);
            int still = s.steps;
            Run(1f);
            Expect("standing still makes no footsteps", s.steps == still && s.jumps == 0);
            int feet0 = p.body.steps;
            p.move = new Vector2(0f, 1f);
            Run(3f);
            int heard = s.steps - still, feet = p.body.steps - feet0;
            Expect($"walking makes footsteps, in time with the feet ({heard} heard, {feet} taken)", heard >= 3 && heard <= feet);
            p.move = Vector2.zero;
            Run(1f);
            int before = s.steps;
            p.jumpPressed = true;
            game.Step(dt);
            Expect("jumping says Hup! once", s.jumps == 1 && !p.grounded);
            p.jumpPressed = true;
            Run(0.2f);
            Expect("no footsteps or second Hup! in the air", s.jumps == 1 && s.steps == before && !p.grounded);
            Run(2f);

            var nest = game.wild.nests.First(n => n.entry.kind == CreatureKind.Calm && n.members.Count >= 3);
            game.Befriend(nest.members[0]);
            Expect("making a friend hums", s.friends == 1);
            Run(1f);
            for (int i = 1; i < nest.members.Count - 1; i++) { game.Befriend(nest.members[i]); Run(1f); }
            int hums = s.friends, parts = game.unlocked.Count;
            game.Befriend(nest.members[nest.members.Count - 1]);
            Expect("the last friend of a species also finds a part, and it hums just once", nest.befriended && game.unlocked.Count == parts + 1 && s.friends == hums + 1);
            Run(1f);
            hums = s.friends;
            var pile = game.bones.piles[0];
            var at = pile.at + new Vector3(0f, 0f, -(p.Radius + 0.6f));
            at.y = Island.Height(at.x, at.z);
            p.transform.position = at;
            p.velocity = Vector3.zero;
            p.useHeld = true;
            Run(0.5f);
            p.useHeld = false;
            Run(0.2f);
            Expect("digging scrapes once, and letting go stops it", s.digs == 1 && !pile.dug && !s.digging.isPlaying);
            p.useHeld = true;
            Run(BonePiles.DigTime + 0.2f);
            p.useHeld = false;
            Expect("starting over scrapes again, once for the whole dig", s.digs == 2);
            Expect("finding a part in a bone pile hums", pile.dug && s.friends == hums + 1);

            int munched = s.munches, ate = game.eaten;
            var eatFruit = typeof(CreatureStageGame).GetMethod("AteFruit", Any);
            eatFruit.Invoke(game, null);
            Expect("eating fruit crunches once, quietly", game.eaten == ate + 1 && s.munches == munched + 1 && s.munching.isPlaying && Mathf.Abs(s.munching.volume - CreatureSounds.FruitVolume * Spork.Menu.GameSettings.Effects) < 1e-3f);
            eatFruit.Invoke(game, null);
            Expect("and a second quick bite does not pile up on it", game.eaten == ate + 2 && s.munches == munched + 1);
            var eatMeat = typeof(CreatureStageGame).GetMethod("AteMeat", Any);
            eatMeat.Invoke(game, null);
            Expect("eating meat sounds juicy right away, not like an apple", s.munches == munched + 1 && s.meatMunches == 1 && s.munching.clip == s.meat[0] && s.munching.pitch == 1f && s.munching.isPlaying);
            eatMeat.Invoke(game, null);
            Expect("and quick bites of meat do not pile up", s.meatMunches == 1);
            s.munching.Stop();

            var foe = game.wild.all.First(w => w.Awake && !w.friend && !w.Giant);
            int snaps = s.bites;
            bool hit = game.Attack(foe), again = game.Attack(foe);
            Expect("each bite in a fight snaps, once", hit && !again && s.bites == snaps + 1);

            p.usePressed = true;
            game.Step(dt);
            Expect("E away from the nest calls no mate", s.mateCalls == 0);
            p.transform.position = LandMating.NestAt + new Vector3(0f, 0f, 2f);
            p.velocity = Vector3.zero;
            p.usePressed = true;
            game.Step(dt);
            Expect("calling a mate at the nest howls once", s.mateCalls == 1 && game.mating.Active);
            p.usePressed = true;
            game.Step(dt);
            Expect("and not again while it is on its way", s.mateCalls == 1);

            Debug.Log("[Spork] creature sounds check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// Check: the stage runs smoothly. Times the game's thinking and the drawing at four spots, and counts the separate
        /// things drawn (each one costs time, so there's a limit).
        [MenuItem("Spork/Check Creature Speed")]
        public static void CheckCreatureSpeed()
        {
            int fails = 0;
            void Expect(string what, bool ok) { Debug.Log($"[Spork] {what}: {(ok ? "ok" : "WRONG")}"); if (!ok) fails++; }
            var game = OpenCreatureStage();
            var p = game.player;
            const float dt = 1f / 60f;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            rt.Create();
            var tiny = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            var forestNest = game.wild.nests.First(n => Island.AreaAt(n.at.x, n.at.z) == Area.Forest);
            var hillNest = game.wild.nests.First(n => Island.AreaAt(n.at.x, n.at.z) == Area.Hills);
            foreach (var (name, at) in new[] { ("your nest", CreatureStageGame.NestFront), ("the forest", forestNest.at + Vector3.forward * 16f), ("the hills", hillNest.at + Vector3.forward * 16f), ("the hilltop", Island.HighestPoint), ("your nest again", CreatureStageGame.NestFront) })
            {
                p.transform.SetPositionAndRotation(new Vector3(at.x, Island.Height(at.x, at.z), at.z), Quaternion.identity);
                p.velocity = Vector3.zero; p.move = Vector2.zero; p.grounded = true;
                // Look at the middle of the island, where the most is.
                game.cam.yaw = Quaternion.LookRotation(new Vector3(-at.x, 0f, -at.z)).eulerAngles.y;
                game.cam.Snap();
                for (int i = 0; i < 20; i++) game.Step(dt);
                float Ms(int times, System.Action a)
                {
                    var w = System.Diagnostics.Stopwatch.StartNew();
                    for (int i = 0; i < times; i++) a();
                    return (float)w.Elapsed.TotalMilliseconds / times;
                }
                float step = Ms(60, () => game.Step(dt)), camera = Ms(60, () => game.cam.Step(dt)), wild = Ms(60, () => game.wild.Step(dt, p, game.cam.Cam)), food = Ms(60, () => game.food.Step(dt, game.cam.Cam));
                var cam = game.cam.Cam;
                var planes = GeometryUtility.CalculateFrustumPlanes(cam);
                var seen = Object.FindObjectsByType<MeshRenderer>().Where(r => r.enabled && GeometryUtility.TestPlanesAABB(planes, r.bounds)).ToList();
                int inWild = seen.Count(r => r.transform.IsChildOf(game.wild.transform)), inFood = seen.Count(r => r.transform.IsChildOf(game.food.transform)), inIsland = seen.Count(r => r.transform.IsChildOf(game.island.transform));
                void Draw()
                {
                    var req = new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination = rt };
                    UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(cam, req);
                    // Reading a pixel back waits for the graphics card to finish.
                    RenderTexture.active = rt;
                    tiny.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                    RenderTexture.active = null;
                }
                Ms(5, Draw);
                float draw = Ms(20, Draw);
                Debug.Log($"[Spork] speed at {name}: thinking {step:0.00} ms (camera {camera:0.00}, creatures {wild:0.00}, food {food:0.00}), drawing {draw:0.00} ms, things drawn {seen.Count} (creatures {inWild}, food {inFood}, island {inIsland})");
                Expect($"at {name} there aren't too many separate things to draw", seen.Count < SpeedMaxThings);
                Expect($"at {name} thinking is quick", step < SpeedMaxStep);
            }
            RenderTexture.active = null;
            rt.Release();
            Debug.Log("[Spork] creature speed check " + (fails == 0 ? "PASSED" : "FAILED x" + fails));
        }

        /// The most separate things in view, and the longest one step of the game may take (ms).
        const int SpeedMaxThings = 1200;
        const float SpeedMaxStep = 4f;

        const float LandCamera_MouseTurn = Spork.CreatureStage.LandCamera.MouseTurn;

        /// Pictures of the island and the creature walking on it.
        public static void RenderCreatureStagePreviews()
        {
            string outDir = Path.GetFullPath("Logs/previews");
            Directory.CreateDirectory(outDir);
            var game = OpenCreatureStage();
            var p = game.player;
            var cam = game.cam.Cam;
            void Shot(string file) => Render(cam, Path.Combine(outDir, file));
            var start = Spork.CreatureStage.CreatureStageGame.NestFront;
            var d = CreatureDesign.Starter();
            d.bodyColor = new Color(0.95f, 0.55f, 0.3f);
            d.Add("crest", 0.85f, 0f);
            d.AddPair("wings_small", 0.6f, 75f);
            p.Apply(d);
            p.move = new Vector2(0f, 1f);
            for (int i = 0; i < 45; i++) game.Step(1f / 30f);
            Shot("62-creature-walking.png");
            // Shaking fruit off a plum tree on the beach, with the screen's bar and hint showing.
            var plum = game.food.trees.Where(t => t.o.kind == 0 && Island.Normal(t.o.at.x, t.o.at.y).y > 0.97f).OrderBy(t => (new Vector2(t.o.at.x, t.o.at.y) - Island.NestSpot).sqrMagnitude).First();
            var by = new Vector3(plum.o.at.x - 1.5f, 0f, plum.o.at.y - plum.o.radius - p.Radius - 0.5f);
            p.transform.SetPositionAndRotation(new Vector3(by.x, Island.Height(by.x, by.z), by.z), Quaternion.Euler(0f, 15f, 0f));
            p.move = Vector2.zero; p.velocity = Vector3.zero;
            game.cam.yaw = 15f; game.cam.pitch = 18f; game.cam.Snap();
            game.xp = 137; game.hud.SetXp(game.xp);
            game.Step(1f / 30f);
            game.hud.Toast("You found the purple beach!", 4f);
            Spork.UI.UiKit.CaptureWith(game.hud.Canvas, cam);
            Shot("64-creature-tree.png");
            p.bitePressed = true;
            for (int i = 0; i < 9; i++) game.Step(1f / 30f);
            game.hud.SetHint(null);
            Shot("64b-creature-fruit-falling.png");
            for (int i = 0; i < 20; i++) game.Step(1f / 30f);
            Shot("64c-creature-fruit-down.png");
            game.hud.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Over the island from high up, looking north.
            game.cam.follow = false;
            cam.transform.position = new Vector3(0f, 230f, -330f);
            cam.transform.LookAt(new Vector3(0f, 0f, -10f));
            var far = cam.farClipPlane;
            cam.farClipPlane = 900f;
            RenderSettings.fog = false;
            Shot("63-island-areas.png");
            cam.farClipPlane = far;
            RenderSettings.fog = true;
            // In the forest, by the lake.
            var at = new Vector3(Island.LakeSpot.x - 12f, 0f, Island.LakeSpot.y - Island.LakeRadius * 1.9f);
            p.transform.position = new Vector3(at.x, Island.Height(at.x, at.z), at.z);
            p.transform.rotation = Quaternion.Euler(0f, 20f, 0f);
            game.cam.yaw = 20f; game.cam.pitch = 12f; game.cam.follow = true; game.cam.Snap();
            Shot("63b-island-forest.png");
            // In the hills, looking at the hilltop.
            var hill = Island.HighestPoint;
            var from = hill + new Vector3(30f, 0f, -45f);
            p.transform.position = new Vector3(from.x, Island.Height(from.x, from.z), from.z);
            float yaw = Mathf.Atan2(hill.x - from.x, hill.z - from.z) * Mathf.Rad2Deg;
            p.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            game.cam.yaw = yaw; game.cam.pitch = 8f; game.cam.Snap();
            Shot("63c-island-hills.png");
            // Gliding off a height.
            p.transform.position += Vector3.up * 5f;
            p.grounded = false; p.jumpHeld = true;
            for (int i = 0; i < 10; i++) game.Step(1f / 30f);
            game.cam.Snap();
            Shot("63d-creature-gliding.png");
            Debug.Log("[Spork] Creature stage previews saved to " + outDir);
        }

        /// Runs just the creature stage's checks and pictures, in one go (CheckEverything runs these too).
        public static void CheckCreature()
        {
            CheckCreatureA();
            CheckCreatureB();
        }

        /// The two halves of CheckCreature. They share nothing, so they can run at the same time in two copies of the project.
        public static void CheckCreatureA()
        {
            RunChecks(new System.Action[] { BuildCreatureStage, CheckLandLook, CheckCreatureDesign, RenderCreatureStudio, CheckCreatureWalking, CheckCreatureHandoff, CheckNewIslands, CheckCreatureFood, CheckCreatureFighting, CheckCreatureSocial });
        }

        public static void CheckCreatureB()
        {
            RunChecks(new System.Action[] { CheckCreaturePack, CheckCreatureNest, CheckCreatureSave, CheckCreatureEnding, CheckCreatureSounds, CheckCreatureUpgrades, CheckLandEvents, CheckCreatureSpeed, CheckCreatureEditor, CheckCreatureArms, CheckSpineDrag, CheckCreatureLook, CheckSpeciesMaker, RenderCreatureStagePreviews });
        }

        /// Just the creator and the creatures' looks: builds the scene (and the part pictures), then checks them.
        public static void CheckCreator()
        {
            RunChecks(new System.Action[] { BuildCreatureStage, CheckLoading, CheckCreatureLook, CheckCreatureEditor, CheckCreatureArms, CheckSpineDrag, CheckSpeciesMaker });
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Spork.CreatureStage;
using Spork.FishStage;
using Spork.Gameplay;
using CityGame = Spork.ModernWarStage.ModernWarGame;
using FlightGame = Spork.SpaceStage.SpaceStageGame;
using Spork.TribeStage;
using Spork.WarStage;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Spork.EditorTools
{
    /// Not a check: pictures of the real, running game, always from the same spots with the same dice and the same time steps, to
    /// lay before and after side by side. Batch mode without -quit: Spork.EditorTools.SporkSameSpots.Take -spotsTo <folder>
    /// [-spotsOnly <part of a name>].
    [InitializeOnLoad]
    public static class SporkSameSpots
    {
        const string Flag = "spork.samespots";
        /// Frames from being put somewhere to the picture.
        const int Settle = 100;

        class Spot { public string name, scene; public Action begin, hold; public int wait = Settle; }
        static readonly List<Spot> spots = new List<Spot>();
        static int at = -1, frame, since;
        static double landingStarted;
        static string scene, to;
        static RenderTexture rt;
        static Texture2D copy;

        static string Arg(string name) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name); return i < 0 ? null : a[i + 1]; }

        public static void Take()
        {
            SessionState.SetBool(Flag, true);
            Directory.CreateDirectory("Logs/test-save");
            EditorSceneManager.OpenScene(PlayFromMenu.MenuScene, OpenSceneMode.Single);
            EditorSceneManager.playModeStartScene = null;
            EditorApplication.EnterPlaymode();
        }

        static SporkSameSpots()
        {
            if (!SessionState.GetBool(Flag, false)) return;
            SaveGame.pathOverride = Path.GetFullPath("Logs/test-save/spots-" + SaveGame.FileName);
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.EnteredPlayMode) return;
                Application.runInBackground = true;
                Application.targetFrameRate = -1;
                Time.captureFramerate = 60;
                ShaderUtil.allowAsyncCompilation = false;
                to = Path.GetFullPath(Arg("-spotsTo") ?? "Logs/spots");
                Directory.CreateDirectory(to);
                rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
                rt.Create();
                copy = new Texture2D(1920, 1080, TextureFormat.RGBA32, false);
                List();
                var only = Arg("-spotsOnly");
                if (only != null) spots.RemoveAll(x => !only.Split(',').Any(o => x.name.Contains(o)));
                Next();
                EditorApplication.update += Tick;
            };
        }

        static T Find<T>() where T : Object => Object.FindAnyObjectByType<T>();

        static void List()
        {
            void Add(string scene, string name, Action begin, Action hold = null, int wait = Settle) => spots.Add(new Spot { scene = scene, name = name, begin = begin, hold = hold, wait = wait });
            Add("MainMenu", "00-menu", () => { });
            foreach (int z in new[] { 0, 2 })
                Add("CellStage", $"1{z}-cell", () => { Find<CellStageGame>().LoadSave(Swimmer(z)); }, () => { var g = Find<CellStageGame>(); g.player.transform.position = Vector3.zero; g.player.Heal(); g.safeUntil = Time.time + 5f; });

            Add("CellStage", "13-jolt", () => Find<CellStageGame>().LoadSave(Swimmer(0)), () =>
            {
                var g = Find<CellStageGame>();
                g.player.transform.position = Vector3.zero;
                g.safeUntil = Time.time + 5f;
                if (since == Settle - 9) g.player.body.Jolt(Time.time);
            });

            // Under the sea.
            void Sea(string name, Func<Vector3> from, Func<Vector3> look) => Add("FishStage", name, () => Find<FishCamera>().enabled = false, () =>
            {
                var g = Find<FishStageGame>();
                g.player.health = 1f;
                var p = from();
                p.y = Mathf.Max(p.y, Bay.SeabedY(p.x, p.z) + 0.35f);
                g.cam.Cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(look() - p));
            });
            Vector3 On(float x, float z, float up) => new Vector3(x, Bay.SeabedY(x, z) + up, z);
            var s0 = Bay.StartSpot;
            Sea("20-reef", () => On(s0.x - 3f, s0.z + 3f, 1.5f), () => On(s0.x - 7.5f, s0.z + 9f, 0.5f));
            Sea("21-sea-floor", () => On(s0.x + 1f, s0.z + 2f, 0.9f), () => On(s0.x - 2f, s0.z + 14f, 1.4f));
            Sea("22-beach", () => new Vector3(8f, 2.6f, 92f), () => new Vector3(-22f, 2f, 126f));

            // As a creature.
            void Land(string name, Func<CreatureStageGame, Vector3> where, float yaw, float time, float pitch) => Add("CreatureStage", name, () => { }, () =>
            {
                var g = Find<CreatureStageGame>();
                var p = where(g);
                p.y = Island.Height(p.x, p.z);
                g.player.scripted = true;
                g.player.move = Vector2.zero;
                g.player.velocity = Vector3.zero;
                g.player.health = 1f;
                g.player.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw + 40f, 0f));
                g.day.time = time;
                g.cam.yaw = yaw;
                g.cam.pitch = pitch;
            });
            Vector3 Place(CreatureStageGame g, string n) => g.island.places.First(x => x.name == n).at;
            Land("30-plains", g => Place(g, "the purple beach") + new Vector3(14f, 0f, 22f), 20f, 0.05f, 12f);
            Land("31-forest", g => Place(g, "the blue forest") + new Vector3(4f, 0f, 3f), 60f, 0.05f, 8f);
            Land("32-lake", g => Place(g, "the lake") + new Vector3(0f, 0f, -Island.LakeRadius * 1.12f), 10f, 0.05f, 16f);
            Land("33-evening", g => Place(g, "the purple beach") + new Vector3(14f, 0f, 22f), -120f, DayCycle.SunsetAt, 8f);
            Land("34-night", g => Place(g, "the purple beach") + new Vector3(14f, 0f, 22f), -30f, DayCycle.MidnightAt, 2f);

            // Follow a real walk on the shore long enough for a line of impressions.
            Add("CreatureStage", "35-trail", () =>
            {
                var g = Find<CreatureStageGame>();
                var p = Place(g, "the lake") + new Vector3(-4f, 0f, -Island.LakeRadius * 1.265f);
                p.y = Island.Height(p.x, p.z);
                g.player.scripted = true;
                g.player.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, 90f, 0f));
                g.player.velocity = Vector3.zero;
                g.player.move = Vector2.up;
                g.player.health = 1f;
                g.cam.yaw = 90f;
                g.cam.pitch = 24f;
                g.day.time = 0.05f;
            });

            // The village from above.
            void Tribe(string name, float distance, float time) => Add("TribeStage", name, () => { }, () =>
            {
                var g = Find<TribeStageGame>();
                g.day.time = time;
                g.view.LookAt(g.home.at, distance);
                g.view.Snap();
            });
            Tribe("40-village", 24f, 0.05f);
            Tribe("41-village-high", 60f, 0.05f);
            Tribe("42-firelight", 16f, DayCycle.MidnightAt);

            // The war stage, through the chief's eyes.
            void War(string name, Func<WarStageGame, (Vector3 from, Vector3 at)> look, float time) => Add("WarStage", name, () => { }, () =>
            {
                var g = Find<WarStageGame>();
                var (from, a) = look(g);
                g.player.health = 100f;
                g.player.Stand(from, 0f);
                var e = Quaternion.LookRotation(a - g.player.Eye).eulerAngles;
                g.player.yaw = e.y;
                g.player.pitch = Mathf.DeltaAngle(0f, e.x);
                g.day.time = time;
            });
            Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
            War("50-war-village", g => (g.startAt, g.Ground(g.fireAt) + Vector3.up * 1.2f), 0.05f);
            War("51-war-hut", g => { var h = Object.FindObjectsByType<HutLife>().OrderBy(x => (x.transform.position - g.fireAt).sqrMagnitude).First().transform; return (g.Ground(h.position + h.forward * 6f + h.right * 1.5f), h.position + Vector3.up * 1.4f); }, 0.05f);
            War("52-war-town", g => { var t = g.camps.town.at; return (g.Ground(t + Flat(g.startAt - t).normalized * 26f), t + Vector3.up * 2f); }, 0.05f);
            War("53-war-sea", g => (g.Ground(g.boat.beach), new Vector3(g.boat.beach.x * 2f, 1f, g.boat.beach.z * 2f)), 0.05f);
            War("54-war-evening", g => (g.startAt, g.Ground(g.fireAt) + Vector3.up * 1.2f), DayCycle.SunsetAt);

            void City(string name, float height, float time) => Add("ModernWarStage", name, () => { }, () =>
            {
                var g = Find<CityGame>();
                g.day.time = time;
                g.view.LookAt(g.pretend.cities[0].at, height);
                g.view.Snap();
            });
            City("60-city", 32f, 0.05f);
            City("61-harbor", 110f, DayCycle.SunsetAt);
            City("62-lamps", 28f, DayCycle.MidnightAt);

            Add("SpaceStage", "70-orbit", () => Find<FlightGame>().hud.lessons.End());
            void Fly(string name, bool inside) => Add("SpaceStage", name, () => { }, () =>
            {
                var g = Find<FlightGame>();
                var p = g.system.star.planets[3];
                var up = (-p.at.normalized + Vector3.up * 0.6f).normalized;
                g.flight.at = p.at + up * (p.radius * 2.1f + 45f);
                g.flight.turn = Quaternion.LookRotation(p.at - g.flight.at, Vector3.up);
                g.view.wantInside = inside;
                g.view.Snap();
            });
            Fly("71-planet", false);
            Fly("72-cockpit", true);
            Add("SpaceStage", "73-landing", () =>
            {
                var g = Find<FlightGame>();
                var p = g.system.star.planets[3];
                g.view.wantInside = false;
                g.flight.at = p.at + (-p.at.normalized + Vector3.up * 0.6f).normalized * (p.radius + 60f);
                if (!g.Land()) throw new InvalidOperationException("Could not start the test landing");
                landingStarted = EditorApplication.timeSinceStartup;
            }, () =>
            {
                // Site creation is asynchronous. Counting frames from orbit can capture the cloud cover.
                var visit = Find<FlightGame>().visit;
                if (visit?.part == Spork.SpaceStage.Visit.Part.Walk) return;
                if (EditorApplication.timeSinceStartup - landingStarted > 45)
                    throw new TimeoutException("The test landing did not finish");
                since = 5;
            });
        }

        static SaveData Swimmer(int z) => new SaveData { stage = "CellStage", cell = Spork.Cell.CellDesign.Starter(), dna = 50, zone = z, progress = (z + 0.1f) / Zones.All.Length };

        static void Next()
        {
            at++;
            since = 0;
            if (at >= spots.Count)
            {
                Debug.Log("[Spork] spots: DONE");
                EditorApplication.update -= Tick;
                SessionState.SetBool(Flag, false);
                EditorApplication.Exit(0);
                return;
            }
            if (spots[at].scene == scene) return;
            scene = spots[at].scene;
            UnityEngine.Random.InitState(5);
            if (scene == "CellStage") SaveGame.Open(Swimmer(0));
            else if (scene == "FishStage") SaveGame.Open(new SaveData { stage = scene, fish = Spork.Fish.FishDesign.Starter(), position = new Vector3(0f, -3f, 0f), goal = 1 });
            else if (scene == "CreatureStage") SaveGame.Open(new SaveData { stage = scene, creature = Spork.Creature.CreatureDesign.Starter(), position = CreatureStageGame.NestFront });
            else if (scene == "WarStage")
            {
                var d = WarStageGame.OnItsOwn(0);
                d.war.discovered = true;
                d.war.GunOf(GunType.Pistol);
                d.war.guns[0] = GunDesign.Ready(GunType.Pistol, TribeColours.All[Mathf.Max(0, d.war.colour)]);
                StageHandoff.StoreWar(d, true);
            }
            else if (scene == "TribeStage") StageHandoff.StoreTribe(Spork.Creature.CreatureDesign.Starter(), 0, 0, new List<Spork.Creature.SpeciesEntry>());
            else if (scene == "ModernWarStage")
            {
                CityGame.full = true;
                StageHandoff.StoreModern(WarStageGame.OnItsOwn(1), true);
            }
            else if (scene == "SpaceStage") StageHandoff.StoreSpace(WarStageGame.OnItsOwn(1), true);
            if (scene != "MainMenu") SceneManager.LoadScene(scene);
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || Time.frameCount == frame) return;
            frame = Time.frameCount;
            AudioListener.volume = 0f;
            var cam = Camera.main;
            if (SceneManager.GetActiveScene().name != scene || cam == null) return;
            var s = spots[at];
            since++;
            if (since < 4) return;
            try
            {
                if (since == 4) s.begin();
                s.hold?.Invoke();
            }
            catch (Exception e) { Debug.Log($"[Spork] spots: {s.name} WRONG {e}"); Next(); return; }
            if (since < s.wait - 40) return;
            RenderPipeline.SubmitRenderRequest(cam, new RenderPipeline.StandardRequest { destination = rt });
            if (since < s.wait) return;
            RenderTexture.active = rt;
            copy.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            copy.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(to, s.name + ".jpg"), copy.EncodeToJPG(92));
            Debug.Log($"[Spork] spots: {s.name} (scene reflections: {Find<Finish>()?.HasReflections})");
            Next();
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using Spork.Cell;
using Spork.Creature;
using Spork.CreatureStage;
using Spork.Fish;
using Spork.FishStage;
using Spork.Gameplay;
using Spork.Menu;
using Spork.ModernWarStage;
using Spork.TribeStage;
using Spork.WarStage;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Spork.EditorTools
{
    /// The trailer's shots, stage by stage. One and the same creature goes through all of them: always the same colour.
    public static partial class SporkBuilder
    {
        static readonly Color HeroColour = new Color(0.2f, 0.78f, 0.74f);

        public static void FilmFirst() => Scenes(("asteroid", FilmAsteroid), ("cell", FilmCells), ("fish", FilmFish), ("creature", FilmCreature));
        public static void FilmSecond() => Scenes(("tribe", FilmTribe), ("war", FilmWar), ("modern", FilmModern), ("fleet", FilmFleet), ("ship", FilmShip));

        static FishDesign HeroFish()
        {
            var d = FishDesign.Starter();
            d.bodyColor = HeroColour;
            d.Add("backfin", 0.55f, 0f, 1.2f);
            return d;
        }

        static CreatureDesign Hero()
        {
            var d = CreatureDesign.Starter();
            d.bodyColor = HeroColour;
            d.Add("crest", 0.85f, 0f);
            d.AddPair("wings_small", 0.6f, 75f);
            return d;
        }

        static void FilmAsteroid()
        {
            ReleaseUiInput();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            game.BuildWorld();
            game.PlayIntro();
            var c = game.cutscene;
            Roll("asteroid", c.cam, 19.4f, (t, dt) => c.Step(dt, false), 20);
        }

        static void FilmCells()
        {
            ReleaseUiInput();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<CellStageGame>();
            Random.InitState(7);
            game.BuildWorld();
            var cam = game.cam.Cam;
            var p = game.player;
            var d = CellDesign.Starter();
            d.bodyColor = new Color(HeroColour.r, HeroColour.g, HeroColour.b, 0.62f);
            p.Apply(d);
            p.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            game.hud.Canvas.enabled = false;
            PlaceFoodNear(game);
            float now = 0f;
            var cells = game.creatures.creatures.ToList();
            // The little ones that are there anyway, called nearer; the big ones wait outside.
            var dice = new System.Random(4);
            var small = cells.Where(c => c.entry.size != CreatureSize.Big && c.Scale * c.body.L < p.body.L * 1.15f).ToList();
            foreach (var c in cells.Except(small)) c.transform.position = new Vector3(400f, 0f, 400f);
            var kinds = small.GroupBy(c => c.entry.design.name).SelectMany(g => g.Take(4)).ToList();
            foreach (var c in small.Except(kinds)) c.transform.position = new Vector3(400f, 0f, 400f);
            cells = kinds.OrderBy(_ => dice.Next()).ToList();
            for (int i = 0; i < cells.Count; i++)
            {
                float a = i * 2.4f, r = 4.6f + i * 0.85f;
                cells[i].transform.position = new Vector3(Mathf.Cos(a) * r, 0f, 3f + Mathf.Sin(a) * r);
                cells[i].transform.rotation = Quaternion.Euler(0f, dice.Next(360), 0f);
            }
            // (Nobody swims through anybody.)
            void Room(Transform who, float room)
            {
                foreach (var c in cells) { var to = c.transform.position - who.position; if (to.magnitude < room && c.transform != who) c.transform.position = who.position + to.normalized * room; }
            }
            void Swim(Transform who, CellBody body, float speed, float dt)
            {
                who.position += who.forward * speed * dt;
                body.swim = 1f;
                body.Beat(dt);
                body.Animate(now);
            }
            void All(float dt)
            {
                now += dt;
                foreach (var c in cells) { c.transform.Rotate(0f, Mathf.Sin(now * 0.7f + c.transform.position.x) * 40f * dt, 0f); Swim(c.transform, c.body, 1.1f, dt); Room(c.transform, 2.6f); }
                Room(p.transform, 2.7f);
                game.food.FaceAll(cam);
            }
            Roll("cell-start", cam, 5f, (t, dt) =>
            {
                All(dt);
                p.transform.rotation = Quaternion.Euler(0f, 18f * Mathf.Sin(t * 1.1f), 0f);
                Swim(p.transform, p.body, 1.7f, dt);
                float high = Mathf.Lerp(5f, 14f, Ease(t / 5f));
                cam.transform.SetPositionAndRotation(p.transform.position + new Vector3(0f, high, 0.5f), Quaternion.Euler(90f, 0f, 0f));
            });
            // Something big comes after it.
            var hunter = CreatureLibrary.All.OrderByDescending(e => e.size).ThenByDescending(e => e.design.parts.Count).First();
            var big = game.creatures.Spawn(hunter, p.transform.position + new Vector3(0f, 0f, -14f));
            Debug.Log($"[Film] cells: {cells.Count}, the hunter is {hunter.design.name}, {hunter.size}");
            Roll("cell-chase", cam, 4f, (t, dt) =>
            {
                All(dt);
                p.transform.rotation = Quaternion.Euler(0f, 35f * Mathf.Sin(t * 2.2f), 0f);
                Swim(p.transform, p.body, 4.2f, dt);
                var to = p.transform.position - big.transform.position;
                big.transform.rotation = Quaternion.Slerp(big.transform.rotation, Quaternion.LookRotation(to), 1f - Mathf.Exp(-4f * dt));
                Swim(big.transform, big.body, Mathf.Lerp(9f, 4.6f, t / 2f), dt);
                float gap = big.body.L * big.Scale + p.body.L * p.transform.localScale.x + 1.3f - 0.7f * Mathf.Abs(Mathf.Sin(t * 4f));
                if (to.magnitude < gap) big.transform.position = p.transform.position - to.normalized * gap;
                Room(big.transform, 6f);
                var mid = Vector3.Lerp(p.transform.position, big.transform.position, 0.45f);
                cam.transform.SetPositionAndRotation(mid + new Vector3(0f, 19f, 0f), Quaternion.Euler(90f, 0f, 0f));
            });
        }

        static void FilmFish()
        {
            var game = OpenFishStage();
            game.hud.Show(false);
            var p = game.player;
            p.Apply(HeroFish());
            var cam = game.cam.Cam;
            for (int i = 0; i < 40; i++) game.Step(1f / 30f);
            p.move = new Vector2(0f, 1f);
            // Behind it, over the reef.
            Roll("fish-swim", cam, 5f, (t, dt) =>
            {
                p.Heal(1f);
                game.cam.yaw += Mathf.Sin(t * 0.9f) * 16f * dt;
                game.Step(dt);
                game.hud.Show(false);
                var b = p.transform;
                float a = Mathf.Lerp(150f, 25f, Ease(t / 5f));
                Aim(cam, b.position + b.rotation * (Quaternion.Euler(-8f, a, 0f) * new Vector3(0f, 0.5f, -4.2f)), b.position + b.forward * 0.4f);
                game.view.Follow();
            });
            // Up toward the light, seen from below.
            var s0 = Bay.StartSpot;
            p.transform.SetPositionAndRotation(new Vector3(s0.x, -9f, s0.z), Quaternion.Euler(-14f, 20f, 0f));
            game.cam.yaw = 20f; game.cam.pitch = -14f; game.cam.Snap();
            Roll("fish-light", cam, 4f, (t, dt) =>
            {
                game.Step(dt);
                game.hud.Show(false);
                var b = p.transform;
                Aim(cam, b.position + Quaternion.Euler(0f, b.eulerAngles.y, 0f) * new Vector3(1.6f - 0.5f * t, -1.3f, 3.6f - 0.5f * t), b.position + Vector3.up * 0.35f);
                game.view.Follow();
            });
            game.cam.pitch = 0f;
            // Hunted.
            p.move = new Vector2(0f, 1f);
            var spot = new Vector3(15f, -9f, -45f);
            p.transform.SetPositionAndRotation(spot, Quaternion.identity);
            foreach (var c in game.creatures.all.ToList()) if ((c.transform.position - spot).magnitude < 30f) game.creatures.Remove(c);
            var e0 = FishLibrary.All.First(e => e.kind == FishKind.Predator);
            var pred = game.creatures.Spawn(e0, FishCreature.Role.Wild, FishLibrary.Scale(FishKind.Predator), spot + new Vector3(1f, 0.6f, -7f));
            pred.transform.rotation = Quaternion.identity;
            game.cam.yaw = 0f; game.cam.pitch = 0f; game.cam.Snap();
            float swum = 0f;
            Roll("fish-hunted", cam, 4f, (t, dt) =>
            {
                p.Heal(1f);
                game.cam.yaw = 14f * Mathf.Sin(t * 2f);
                game.Step(dt);
                game.hud.Show(false);
                // (It keeps right behind.)
                var tail = p.transform.position - p.transform.forward * Mathf.Lerp(8.5f, 4.9f, Ease(t / 4f)) + Vector3.up * 0.25f;
                pred.transform.position = tail;
                pred.transform.rotation = Quaternion.Slerp(pred.transform.rotation, Quaternion.LookRotation(p.transform.position - tail), 1f - Mathf.Exp(-6f * dt));
                pred.body.swim = 1f;
                pred.body.Tick(dt * 1.6f);
                pred.body.Animate(swum += dt);
                var b = p.transform;
                Aim(cam, b.position + b.forward * 3.4f + b.right * 1.3f + Vector3.up * 0.55f, Vector3.Lerp(b.position, tail, 0.45f));
                game.view.Follow();
            });
            game.creatures.Remove(pred);
            // Out of the water.
            game = OpenFishStage();
            game.hud.Show(false);
            p = game.player;
            p.Apply(HeroFish());
            cam = game.cam.Cam;
            p.transform.position = game.bay.Constrain(new Vector3(6f, -1.2f, 88f), p.Radius);
            p.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            game.cam.yaw = 0f;
            game.cam.Snap();
            game.shore.Begin();
            Roll("fish-ashore", cam, 7f, (t, dt) =>
            {
                game.Step(dt);
                game.hud.Show(false);
                game.view.Follow();
            }, 7);
        }

        static void FilmCreature()
        {
            var game = OpenCreatureStage();
            game.hud.Show(false);
            var p = game.player;
            var cam = game.cam.Cam;
            p.Apply(Hero());
            game.cam.follow = false;
            game.events.on = false;
            void Stand(Vector3 at, float yaw)
            {
                p.transform.SetPositionAndRotation(new Vector3(at.x, Island.Height(at.x, at.z), at.z), Quaternion.Euler(0f, yaw, 0f));
                p.velocity = Vector3.zero; p.vy = 0f; p.grounded = true; game.cam.yaw = yaw; p.stamina = 1f; p.tired = false;
            }
            Vector3 Over(Vector3 q, float up) => new Vector3(q.x, Mathf.Max(q.y, Island.Height(q.x, q.z) + up), q.z);
            void Go(float dt) { p.Heal(1f); p.hunger = 1f; p.stamina = 1f; game.Step(dt); game.hud.Show(false); }
            Vector3 Place(string n) => game.island.places.First(x => x.name == n).at;
            var nest = Place("the purple beach");
            // Its first steps, in the early light.
            game.day.time = 0.965f;
            Stand(nest + new Vector3(14f, 0f, 22f), 20f);
            p.move = Vector2.up;
            for (int i = 0; i < 20; i++) Go(1f / 30f);
            Roll("land-steps", cam, 5f, (t, dt) =>
            {
                Go(dt);
                var b = p.transform;
                var from = b.position + Quaternion.Euler(0f, Mathf.Lerp(200f, 120f, Ease(t / 5f)) + b.eulerAngles.y, 0f) * Vector3.back * 4.6f;
                Aim(cam, Over(from + Vector3.up * 1.5f, 1.3f), b.position + Vector3.up * 0.9f);
            });
            // Running with friends.
            game.day.time = 0.06f;
            Stand(nest + new Vector3(20f, 0f, 40f), 20f);
            var friends = game.wild.all.Where(w => !w.Giant).GroupBy(w => w.Name).Select(g => g.First()).Take(3).ToList();
            foreach (var f in friends) { f.friend = true; game.wild.Invite(f); }
            game.wild.PackToPlayer(p);
            p.sprintHeld = true;
            for (int i = 0; i < 40; i++) Go(1f / 30f);
            Debug.Log("[Film] friends: " + string.Join(", ", friends.Select(f => f.Name)) + $", pack {game.wild.pack.Count}");
            Roll("land-pack", cam, 5f, (t, dt) =>
            {
                Go(dt);
                var b = p.transform;
                Aim(cam, Over(b.position + b.forward * Mathf.Lerp(5.6f, 4.4f, t / 5f) + b.right * Mathf.Lerp(3.6f, -2f, Ease(t / 5f)) + Vector3.up * 0.9f, 0.7f), b.position - b.forward * 1.2f + Vector3.up * 0.9f);
            });
            // A giant.
            foreach (var f in friends) { game.wild.SendHome(f); f.gameObject.SetActive(false); }
            p.sprintHeld = false;
            var giant = game.wild.giants.First();
            Debug.Log($"[Film] giant {giant.Name}, {giant.Height:0.0} m");
            var side = Flat(p.transform.position - giant.Position).normalized;
            Stand(giant.Position + side * 13f, Quaternion.LookRotation(-side).eulerAngles.y);
            p.move = Vector2.zero;
            Roll("land-giant", cam, 5f, (t, dt) =>
            {
                Go(dt);
                var b = p.transform;
                Aim(cam, Over(b.position + side * 4.2f + Vector3.Cross(side, Vector3.up) * Mathf.Lerp(2.2f, 0.6f, t / 5f) + Vector3.up * 0.5f, 0.4f), giant.Position + Vector3.up * giant.Height * 0.55f);
            });
            // Fire from the sky, by night.
            game.day.time = 0.7f;
            Stand(nest + new Vector3(24f, 0f, 30f), 20f);
            p.move = Vector2.up; p.sprintHeld = true;
            game.events.on = true;
            game.events.Begin(LandEvents.Kind.Stars);
            for (int i = 0; i < 30 * 8; i++) { p.move = Vector2.zero; Go(1f / 30f); game.day.time = 0.7f; }
            p.move = Vector2.up;
            Roll("land-stars", cam, 8f, (t, dt) =>
            {
                Go(dt);
                game.day.time = 0.7f;
                var b = p.transform;
                Aim(cam, Over(b.position + b.forward * 5.2f + b.right * (2.4f - 0.4f * t) + Vector3.up * 0.5f, 0.55f), b.position - b.forward * 2f + Vector3.up * 2.1f);
            }, 8);
            game.events.Stop();
            game.events.stars.Clear();
            game.events.on = false;
            // Its face, close.
            game.day.time = 0.04f;
            Stand(nest + new Vector3(14f, 0f, 22f), 200f);
            p.move = Vector2.zero; p.sprintHeld = false;
            for (int i = 0; i < 40; i++) Go(1f / 30f);
            Roll("land-face", cam, 4f, (t, dt) =>
            {
                Go(dt);
                var b = p.transform;
                Aim(cam, Over(b.position + b.forward * Mathf.Lerp(3.4f, 2.3f, Ease(t / 4f)) + b.right * 0.75f + Vector3.up * 1.05f, 0.4f), b.position + b.forward * 0.7f + Vector3.up * 0.95f);
            });
            // On the hilltop with its pack, by night, when lightning sets the tree beside them on fire (the end of the stage).
            if (Wanted("land-fire-a") || Wanted("land-fire-b"))
            {
                p.Apply(Hero());
                foreach (var f in friends) { f.gameObject.SetActive(true); f.friend = true; game.wild.Invite(f); }
                foreach (var tag in new[] { "a", "b" })
                {
                    if (!Wanted("land-fire-" + tag)) continue;
                    var end = game.ending;
                    end.Begin();
                    for (int i = 0; i < 30 * 30 && !(end.phase == HilltopEnding.Phase.Night && end.clock > HilltopEnding.NightTime - 1.8f); i++) game.Step(1f / 30f);
                    Debug.Log($"[Film] hilltop: {end.phase} {end.clock:0.00}, pack {game.wild.pack.Count}");
                    var mid = (end.top + end.treeAt) * 0.5f;
                    var across = Vector3.Cross(Vector3.up, end.treeAt - end.top).normalized;
                    if (Vector3.Dot(across, p.transform.forward) < 0f) across = -across;
                    // Its friends stand behind it, clear of the camera, and they all look toward the tree.
                    var toTree = Flat(end.treeAt - end.top).normalized;
                    var facing = Quaternion.LookRotation(toTree + across * 0.75f);
                    p.transform.rotation = facing;
                    for (int i = 0; i < game.wild.pack.Count; i++)
                    {
                        var at = end.top - across * (2.6f + 1.1f * i) - toTree * (i * 2.6f - 1.6f);
                        game.wild.pack[i].transform.SetPositionAndRotation(new Vector3(at.x, Island.Height(at.x, at.z), at.z), facing);
                    }
                    Roll("land-fire-" + tag, cam, 4f, (t, dt) =>
                    {
                        game.Step(dt);
                        game.hud.Show(false);
                        float k = Ease(t / 4f);
                        if (tag == "b") Aim(cam, Over(mid + across * Mathf.Lerp(6f, 5f, k) + (end.top - mid) * 1.5f + Vector3.up * Mathf.Lerp(1f, 1.5f, k), 0.7f), mid + (end.top - mid) * 0.15f + Vector3.up * Mathf.Lerp(2.1f, 2.6f, k));
                    }, 6, end.card);
                    end.Stop();
                    game.hud.Show(false);
                    game.cam.follow = false;
                }
                foreach (var f in friends) { game.wild.SendHome(f); f.gameObject.SetActive(false); }
            }
            // The maker: a creature comes together, part by part.
            game.day.time = 0.05f;
            var bare = CreatureDesign.Bare();
            var steps = new List<CreatureDesign>();
            CreatureDesign Next(System.Action<CreatureDesign> with) { var d = (steps.Count > 0 ? steps[^1] : bare).Clone(); with?.Invoke(d); steps.Add(d); return d; }
            var full = Hero();
            Next(d => { d.sections = full.Clone().sections; d.bodyColor = new Color(0.75f, 0.75f, 0.78f); d.pattern = CreaturePattern.Plain; });
            Next(d => { d.AddLegs(0.64f); d.AddLegs(0.28f); });
            Next(d => d.Add("snout_land", 1f, 0f));
            Next(d => d.AddPair("eye_blue", 0.9f, 56f, 1.1f));
            Next(d => { d.bodyColor = HeroColour; d.pattern = CreaturePattern.Saddle; });
            Next(d => d.Add("crest", 0.85f, 0f));
            Next(d => d.AddPair("arms", 0.7f, 82f));
            Next(d => d.AddPair("wings_big", 0.55f, 72f));
            Next(d => d.Add("tailclub", 0f, 0f));
            var e = game.editor;
            foreach (var (tag, at) in new[] { ("a", 0) })
            {
                e.Open(steps[0], 500, CreaturePartCatalog.All.Select(x => x.id));
                int shown = -1;
                Roll("maker-creature", cam, 5f, (t, dt) =>
                {
                    int k = Mathf.Min(steps.Count - 1, (int)(t / 0.45f));
                    if (k != shown) { shown = k; e.Open(steps[k], 500 - 30 * k, CreaturePartCatalog.All.Select(x => x.id)); }
                    e.yaw = 150f + 14f * t;
                    e.zoom = 0.8f;
                    game.Step(dt);
                }, 5, e.Canvas);
            }
        }

        static void FilmTribe()
        {
            var made = TribeLibrary.All.ToList();
            float shadows = -1f;
            SaveGame.pathOverride = TestSavePath(true);
            try
            {
                if (made.Count < 4) TribeLibrary.UseForNow(TribeLibrary.StandIns());
                var game = OpenTribeStage(0, Hero());
                shadows = TribeStageGame.SetShadows(TribeStageGame.ShadowDistance);
                BigVillage(game);
                game.strangers.peaceful = true;
                game.wild.next = 1e6f;
                game.hud.Canvas.enabled = false;
                var cam = game.view.Cam;
                var home = game.home.at;
                game.day.time = 0.06f;
                for (int i = 0; i < 200; i++) game.Step(1f / 20f);
                Vector3 G(Vector3 q, float up) => new Vector3(q.x, Mathf.Max(q.y, Island.Height(q.x, q.z) + up), q.z);
                Roll("tribe-village", cam, 5f, (t, dt) =>
                {
                    game.Step(dt);
                    float a = Mathf.Lerp(20f, 65f, t / 5f);
                    Aim(cam, G(home + Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 7f, -20f), 2f), home + Vector3.up * 1.2f);
                });
                game.strangers.SettleAll(TribeEnding.Kind.Gathering);
                game.ending.Begin(TribeEnding.Kind.Gathering, true);
                for (int i = 0; i < 80; i++) game.Step(1f / 60f);
                foreach (int turn in new[] { 0, 60, 120, 180, 240, 300 })
                {
                    if (!Wanted("tribe-near-" + turn)) continue;
                    game.ending.Begin(TribeEnding.Kind.Gathering, true);
                    for (int i = 0; i < 80; i++) game.Step(1f / 60f);
                    Roll("tribe-near-" + turn, cam, 3f, (t, dt) =>
                    {
                        game.Step(dt);
                        var f = game.ending.fire;
                        Aim(cam, G(f + Quaternion.Euler(0f, turn + 5f * t, 0f) * new Vector3(0f, 3.6f, 10.5f), 2f), f + Vector3.up * 1.5f);
                    });
                }
                game.ending.Begin(TribeEnding.Kind.Gathering, true);
                for (int i = 0; i < 80; i++) game.Step(1f / 60f);
                Roll("tribe-dance", cam, 27f, (t, dt) => game.Step(dt), 14);
                game = OpenTribeStage(0, Hero());
                BigVillage(game);
                game.strangers.peaceful = true;
                game.hud.Canvas.enabled = false;
                cam = game.view.Cam;
                game.strangers.SettleAll(TribeEnding.Kind.March);
                game.ending.Begin(TribeEnding.Kind.March, true);
                for (int i = 0; i < 80; i++) game.Step(1f / 60f);
                Roll("tribe-march", cam, 27f, (t, dt) => game.Step(dt), 14);
            }
            finally { if (shadows > 0f) TribeStageGame.SetShadows(shadows); TribeLibrary.UseForNow(made); Island.Use(0); }
        }

        static void FilmWar()
        {
            SaveGame.pathOverride = TestSavePath(true);
            AutoSave.On = false;
            // The first bang.
            var tribe = OpenTribeStage(0, Hero());
            BigVillage(tribe);
            tribe.ToWar(true);
            var (data, _) = StageHandoff.TakeWar();
            StageHandoff.StoreWar(data, true);
            var war = StartStage<WarStageGame>(WarScenePath);
            war.discovery.canvas.enabled = false;
            for (float t = 0f; t < 40f && war.discovery.phase < Discovery.Phase.Blast; t += 1f / 30f) war.Step(1f / 30f);
            Roll("war-blast", war.cam, 6f, (t, dt) => war.Step(dt), 10);
            // The story: rafts, and the fleet that comes.
            Random.InitState(5);
            StageHandoff.StoreWar(WithFirstGun(0), true);
            war = StartStage<WarStageGame>(WarScenePath);
            var s = war.story;
            void To(SailingStory.Shot shot) { while (s.clock < SailingStory.At(shot) + 0.25f) { s.Step(1f / 30f, false); war.Tidy(1f / 30f); } }
            foreach (var (shot, secs) in new[] { (SailingStory.Shot.Farewell, 5f), (SailingStory.Shot.Sea, 3.9f), (SailingStory.Shot.GunsJoy, 2.9f), (SailingStory.Shot.Fleet, 3.7f), (SailingStory.Shot.Shore, 3.2f) })
            {
                To(shot);
                Roll("war-" + shot.ToString().ToLowerInvariant(), war.cam, secs, (t, dt) => { s.Step(dt, false); war.Tidy(dt); });
            }
            // The towns over the sea, from the air.
            for (int k = 1; k < Isles.Many; k++)
            {
                Random.InitState(5);
                war = OpenAbroad(k);
                war.camps.squad.StayHome();
                var town = war.camps.town;
                war.hud.canvas.enabled = false;
                if (k == 1) StandBeforeGate(war, 15f); else StandOff(war, town.at, 24f);
                for (int i = 0; i < 70; i++) { war.player.health = 100f; war.Step(1f / 60f); }
                war.hands.gameObject.SetActive(false);
                var cam = war.cam;
                float wide = cam.fieldOfView;
                Roll("war-town-" + k, cam, 5f, (t, dt) =>
                {
                    war.player.health = 100f;
                    war.Step(dt);
                    foreach (var x in town.post.soldiers) x.far.Show(true);
                    var from = town.wall != null ? town.wall.outwards : Flat(war.startAt - town.at).normalized;
                    var eye = war.Ground(town.at + Quaternion.Euler(0f, Mathf.Lerp(45f, 5f, Ease(t / 5f)), 0f) * from * Mathf.Lerp(42f, 28f, t / 5f));
                    eye.y = Mathf.Max(eye.y + 2f, town.at.y + Mathf.Lerp(20f, 9f, Ease(t / 5f)));
                    Aim(cam, eye, town.at + Vector3.up * 2f);
                    cam.fieldOfView = 50f;
                });
                cam.fieldOfView = wide;
                war.hands.gameObject.SetActive(true);
                // The fight, as the player sees it.
                StandOff(war, town.post.soldiers.First(x => !x.leader).at, 12f);
                foreach (var x in town.post.soldiers.Take(5)) x.Alarm(war.player.transform.position);
                for (int i = 0; i < 90; i++) { war.player.health = 100f; war.Step(1f / 60f); }
                Roll("war-fight-" + k, cam, 6f, (t, dt) =>
                {
                    war.player.health = 100f;
                    var foe = town.post.soldiers.Where(x => x.Able).OrderBy(x => x.Away).FirstOrDefault();
                    if (foe != null)
                    {
                        var a = Quaternion.LookRotation(foe.Middle - war.player.Eye).eulerAngles;
                        war.player.yaw = Mathf.LerpAngle(war.player.yaw, a.y, 1f - Mathf.Exp(-7f * dt));
                        war.player.pitch = Mathf.Lerp(war.player.pitch, Mathf.DeltaAngle(0f, a.x), 1f - Mathf.Exp(-7f * dt));
                    }
                    if ((int)(t / 0.7f) != (int)((t - dt) / 0.7f)) war.player.shootPressed = true;
                    war.Step(dt);
                }, 6);
            }
        }

        static void FilmModern()
        {
            // A tour of the cities by day and by night.
            var g = OpenModernStage(1, true);
            g.hud.canvas.enabled = false;
            g.day.time = 0.3f;
            Pass(g, 2f);
            var towns = g.pretend.cities.Where(c => !c.empty).ToList();
            foreach (var (time, tag) in new[] { (0.3f, "day"), (0.56f, "dusk"), (0.76f, "night") })
                for (int i = 0; i < 6; i++)
                {
                    int k = (i * 2 + (tag == "night" ? 1 : 0)) % towns.Count;
                    if (!Wanted($"city-{tag}-{k}")) continue;
                    g.day.time = time;
                    g.LookAt(towns[k].at, 34f, 40f);
                    Pass(g, 1f);
                    Roll($"city-{tag}-{k}", g.cam, 4f, (t, dt) =>
                    {
                        g.day.time = time;
                        g.view.wantYaw = g.view.yaw = 30f + 9f * t;
                        g.view.wantDistance = g.view.distance = Mathf.Lerp(46f, 24f, Ease(t / 4f));
                        g.Step(dt);
                    }, 2);
                }
            // Down in the streets, lamps lit.
            foreach (int k in new[] { 0, 3, 9 })
            {
                if (!Wanted("street-" + k)) continue;
                g.LookAt(towns[k].at, 34f, 40f);
                Pass(g, 1f);
                Roll("street-" + k, g.cam, 4f, (t, dt) =>
                {
                    g.day.time = 0.7f + 0.01f * t;
                    g.view.wantDistance = g.view.distance = 30f;
                    g.Step(dt);
                    var c = towns[k].at;
                    var eye = c + Quaternion.Euler(0f, (k == 0 ? 50f : k == 3 ? 53f : 30f) + 4f * t, 0f) * Vector3.back * Mathf.Lerp(21f, 17.5f, t / 4f);
                    eye.y = Mathf.Max(c.y, g.world.Height(eye.x, eye.z)) + Mathf.Lerp(2.6f, 4.6f, Ease(t / 4f));
                    Aim(g.cam, eye, c + Vector3.up * 4.5f);
                    g.StepLook(0f);
                });
            }
        }

        /// No strength bars over anybody while filming.
        static void NoBars(Component g)
        {
            foreach (var t in Object.FindObjectsByType<Transform>()) if (t.name == "strength") t.gameObject.SetActive(false);
        }

        static void FilmFleet()
        {
            var g = WithField(5, 1);
            g.hud.canvas.enabled = false;
            var f = g.fleet;
            var dice = new System.Random(8);
            var reds = new[] { new Color(0.93f, 0.4f, 0.32f), new Color(0.98f, 0.75f, 0.25f), new Color(0.5f, 0.45f, 0.85f) };
            // Planes over the sea.
            var isle = g.world.islands.Where(i => i != g.world.Yours).OrderBy(i => Flat(i.at, g.city.at)).First();
            var way = (isle.at - g.city.at).normalized;
            // (Each with another hull.)
            Design Another(Design d, int body) { d.body = body; if (d.Air && !d.Hangs && d.In(PartSlot.Wings) == null) d.Put("twowings"); return d; }
            for (int i = 0; i < 5; i++) f.Add(Another(Design.SurpriseAir(dice, p => true, i % 2 == 0 ? g.Colour : reds[i % 3]), new[] { 7, 4, 6, 5, 1 }[i]), f.Airfield.at + new Vector3(i * 7f - 14f, 0f, i % 2 * 8f), 0f, 0);
            foreach (var v in f.yours) v.n.speed = 14f;
            f.Send(f.yours, isle.at);
            Pass(g, Flat(isle.at, g.city.at) * 0.3f / 14f);
            Vector3 Mid(IEnumerable<Vehicle> all) { var l = all.ToList(); return l.Aggregate(Vector3.zero, (a, v) => a + v.body.transform.position) / l.Count; }
            float yaw = Quaternion.LookRotation(way).eulerAngles.y;
            Roll("planes", g.cam, 5f, (t, dt) =>
            {
                g.view.wantFocus = g.view.focus = Mid(f.yours);
                g.view.wantDistance = g.view.distance = 40f;
                g.Step(dt);
                var m = Mid(f.yours);
                Aim(g.cam, m + Quaternion.Euler(0f, yaw + Mathf.Lerp(150f, 100f, t / 5f), 0f) * new Vector3(0f, 4f, -24f), m + Vector3.up * 0.5f);
                g.StepLook(0f);
            });
            foreach (var v in f.yours.ToList()) f.Remove(v);
            // Vehicles on the road, and a storm on a city.
            var near = g.towns.all.Skip(1).OrderBy(t => t.rank).First();
            var us = LandAt(g, near, 9);
            foreach (var v in us) { v.at = f.ways.On(near.isle).Snap(near.At + Quaternion.Euler(0f, us.IndexOf(v) * 9f, 0f) * Vector3.forward * 70f, 0); v.most = v.strength = 900f; }
            f.Attack(us, near.towers.First(x => x.Stands));
            Pass(g, 1f, 0.05f);
            // (Nobody drives right beside the one in front of the camera.)
            var first = us[us.Count / 2];
            int back = 0;
            foreach (var v in us)
                if (v != first && Flat(v.at, first.at) < 8f) { var ahead = first.body.transform.forward; v.at = f.ways.On(near.isle).Snap(first.at - Flat(ahead).normalized * (10f + 8f * back++), 0); }
            Roll("storm-drive", g.cam, 5f, (t, dt) =>
            {
                g.view.wantFocus = g.view.focus = Mid(us);
                g.view.wantDistance = g.view.distance = 40f;
                g.Step(dt);
                var lead = us[us.Count / 2];
                var fwd = lead.body.transform.forward; fwd.y = 0f; fwd.Normalize();
                var m = lead.body.transform.position;
                var eye = m + fwd * Mathf.Lerp(8.5f, 6.5f, t / 5f) + Vector3.Cross(Vector3.up, fwd) * Mathf.Lerp(-5.5f, -3f, t / 5f);
                eye.y = Mathf.Max(m.y + 2.4f, g.world.Height(eye.x, eye.z) + 2f);
                Aim(g.cam, eye, m - fwd * 2f + Vector3.up * 1f);
                g.StepLook(0f);
                NoBars(g);
            });
            Pass(g, 2f, 0.05f);
            Roll("storm-fight", g.cam, 7f, (t, dt) =>
            {
                g.view.wantFocus = g.view.focus = Vector3.Lerp(Mid(us), near.At, 0.3f);
                g.view.wantDistance = g.view.distance = Mathf.Lerp(36f, 26f, t / 7f);
                g.view.wantYaw = g.view.yaw = Quaternion.LookRotation(Flat(near.At - Mid(us))).eulerAngles.y + 25f + 6f * t;
                g.Step(dt);
                var m = Mid(us);
                var to = Flat(near.At - m).normalized;
                var eye = m - Quaternion.Euler(0f, 24f - 7f * t, 0f) * to * Mathf.Lerp(17f, 13f, t / 7f);
                eye.y = Mathf.Max(m.y, g.world.Height(eye.x, eye.z)) + 6f;
                Aim(g.cam, eye, m + to * 12f + Vector3.up * 1.5f);
                g.StepLook(0f);
                NoBars(g);
            }, 7);
            // The maker.
            g.data.modern.parts.AddRange(new[] { "tracks", "net", "wedge" });
            g.OpenMaker(0);
            var maker = g.maker;
            maker.OpenFolder(0);
            Roll("maker-vehicle", g.cam, 4f, (t, dt) =>
            {
                int k = (int)(t / 0.5f), was = (int)((t - dt) / 0.5f);
                if (k != was)
                {

                    if (k == 2) maker.Put(DesignParts.Of("tracks"));
                    if (k == 3) maker.Put(DesignParts.Of("net"));
                }
                maker.yaw = 120f + 22f * t;
                g.Step(dt);
            }, 5, maker.canvas);
            g.maker.Finish();
            // Boats.
            g = WithYard(5, 1);
            g.hud.canvas.enabled = false;
            f = g.fleet;
            var h = WithHarbour(g);
            var sea = f.ways.Afloat(h.at + Quaternion.Euler(0f, h.yaw, 0f) * Vector3.back * 40f);
            var out_ = Flat(sea - g.city.at).normalized;
            var ships = new List<Vehicle>();
            for (int i = 0; i < 5; i++) ships.Add(f.Add(i == 0 ? g.data.modern.boats[1] : Another(Design.SurpriseBoat(dice, p => true, i == 2 ? reds[1] : g.Colour), 3 + i), f.ways.Afloat(sea + out_ * (i / 2) * -11f + Vector3.Cross(Vector3.up, out_) * (i % 2 == 0 ? 7f : -7f)), Quaternion.LookRotation(out_).eulerAngles.y, 0));
            f.Send(ships, f.ways.Afloat(sea + out_ * 120f));
            Pass(g, 2.5f);
            Roll("boats", g.cam, 5f, (t, dt) =>
            {
                g.view.wantFocus = g.view.focus = Mid(ships);
                g.view.wantDistance = g.view.distance = 36f;
                g.Step(dt);
                var m = Mid(ships);
                Aim(g.cam, m + out_ * Mathf.Lerp(34f, 29f, t / 5f) + Vector3.Cross(Vector3.up, out_) * Mathf.Lerp(-17f, 6f, Ease(t / 5f)) + Vector3.up * Mathf.Lerp(3f, 6f, t / 5f), m + Vector3.up * 2.5f);
                g.StepLook(0f);
            });
        }

        static void FilmShip()
        {
            var g = WholeSea(1, 12);
            Grown(g);
            // (The one you made with Spork > Remake the Trailer Ship, if there is one.)
            WithShip(g, SporkTrailerShip.Read());
            g.LiftOff();
            var e = g.ending;
            e.canvas.enabled = false;
            var ship = g.yard.ship;
            // (A rocket is higher than it is long.)
            bool rocket = ship.Size.y > ship.Size.z * 1.3f;
            Roll("ship", g.cam, ModernEnding.Whole + 4f, (t, dt) =>
            {
                g.Step(dt);
                if (!rocket) return;
                // (All of it is to be seen as it leaves.)
                if (e.shot == ModernEnding.Shot.LetGo) g.cam.transform.position -= g.cam.transform.forward * 9f;
                ship.transform.rotation = NoseAhead(e.shot, ship.transform.rotation);
                if (e.shot != ModernEnding.Shot.Dawn && e.shot != ModernEnding.Shot.LetGo) ship.Burn(1f, t, 0f, g.cam);
            }, 24);
        }
    }
}

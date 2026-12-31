using System.Collections.Generic;
using Spork.Cell;
using Spork.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.FishStage
{
    /// The fish stage's ending: when the fish reaches the shore, the camera swings round to the side, the fish swims up
    /// into the shallows with a splash, then pulls itself up the purple grass beach in heaves of its fins. Then the
    /// screen fades and the creature stage opens with this fish, straight in the creature creator, where it has legs.
    public class ShoreCrawl : MonoBehaviour
    {
        public enum Phase { None, Swim, Crawl, Fade }

        /// How long each part takes (seconds): swimming into the shallows, crawling up the beach, and the fade.
        public const float SwimTime = 2.2f, CrawlTime = 6f, FadeTime = 1.4f;
        /// How many heaves it takes to get up the beach.
        public const int Heaves = 6;
        /// How far up the sand (from the water's edge) the fish crawls: never past where the grass starts.
        public const float BeachReach = 10f;
        /// The camera: how far to the side and how high it sits, and how long it takes to swing round.
        public const float CamSide = 9f, CamHeight = 2.2f, CamSwing = 1.6f;

        public Phase phase;
        public float clock;
        /// Where the fish starts, where it reaches the water's edge, and where it stops on the beach.
        public Vector3 from, edge, land;
        public Canvas cover;
        public Image fade;
        /// True once the creature stage has been asked for (so it only happens once).
        public bool leaving;
        public bool splashed;
        public readonly List<(Transform t, Vector3 v)> drops = new List<(Transform, Vector3)>();

        /// The gap kept between the fish's lowest point and the sand, and how fast it settles back down onto it (m/s).
        public const float SandGap = 0.05f, SettleSpeed = 1.2f;
        /// How far the fish is lifted from its path so that no part of it is in the sand.
        float lift;
        readonly List<Vector3> corners = new List<Vector3>();

        FishStageGame game;
        Vector3 camFrom;
        Quaternion camFromRot;

        public bool Active => phase != Phase.None;

        public void Init(FishStageGame g)
        {
            game = g;
            BuildCover();
        }

        /// The water's edge straight up the beach from x: the first spot where the sand comes up to the surface.
        public static float EdgeZ(float x)
        {
            for (float z = Bay.ShoreZ - 20f; z < Bay.ShoreZ + 30f; z += 0.25f)
                if (Bay.SeabedY(x, z) >= Bay.WaterY - 0.15f) return z;
            return Bay.ShoreZ;
        }

        /// Where the purple grass starts, going up the beach from the water's edge.
        public static float GrassZ(float x, float edgeZ)
        {
            for (float z = edgeZ; z < Bay.ShoreZ + Bay.BeachEnd - 6f; z += 0.25f)
                if (Bay.IsGrass(x, z)) return z;
            return edgeZ + 12f;
        }

        /// Starts the ending (the fish has reached the shore).
        public void Begin()
        {
            if (Active || game == null) return;
            var p = game.player;
            game.mating.Cancel();
            game.mode = FishStageGame.Mode.Ending;
            game.hud.Show(false);
            game.cam.follow = false;
            from = p.transform.position;
            float x = Mathf.Clamp(from.x, -Bay.HalfWidth + 20f, Bay.HalfWidth - 20f);
            float ez = EdgeZ(x);
            edge = new Vector3(x, Bay.WaterY - p.Radius * 0.7f, ez - 1.5f);
            float lz = Mathf.Min(ez + BeachReach, GrassZ(x, ez));
            land = new Vector3(x, Bay.SeabedY(x, lz) + p.Radius * 0.55f, lz);
            camFrom = game.cam.Cam.transform.position;
            camFromRot = game.cam.Cam.transform.rotation;
            phase = Phase.Swim;
            clock = 0f;
            splashed = false;
            lift = 0f;
            bent.Clear();
        }

        /// How far each part is bent up out of the sand (degrees), by its number in the design.
        readonly Dictionary<int, float> bent = new Dictionary<int, float>();
        public IReadOnlyDictionary<int, float> Bent => bent;
        public const float BendStep = 4f, MostBend = 170f, UnbendSpeed = 60f;

        /// How deep the lowest point of a thing (and all that is on it) is in the sand. Below 0: how far it is above it.
        float Deep(Transform thing)
        {
            float deep = float.MinValue;
            foreach (var f in thing.GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null) continue;
                f.sharedMesh.GetVertices(corners);
                var place = f.transform.localToWorldMatrix;
                foreach (var c in corners)
                {
                    var w = place.MultiplyPoint3x4(c);
                    deep = Mathf.Max(deep, Bay.SeabedY(w.x, w.z) - w.y);
                }
            }
            return deep;
        }

        /// The same for the whole fish, and for just its body.
        public float DeepInSand() => Deep(game.player.body.transform);
        public float BodyInSand() => Deep(game.player.body.Skin.transform);

        /// Keeps the whole fish out of the sand. Swimming, it only rises when it has to; crawling, its belly lies on the
        /// sand. Fins, tail and other parts that would go into the sand bend up out of it.
        void KeepOnSand(Vector3 at, float dt)
        {
            var p = game.player;
            float need = BodyInSand() + SandGap;
            if (phase == Phase.Swim) need = Mathf.Max(0f, need);
            // Up at once, down gently, so it doesn't shake.
            lift = Mathf.Max(need, lift - SettleSpeed * dt);
            p.transform.position = at + Vector3.up * lift;
            foreach (var part in p.design.parts)
            {
                var t = p.body.PartModel(part.uid);
                if (t == null) continue;
                bent.TryGetValue(part.uid, out float angle);
                angle = Mathf.Max(0f, angle - UnbendSpeed * dt);
                // Swing it up the way it points; one pointing straight down folds flat to the side.
                var r = t.GetComponentInChildren<Renderer>();
                var way = r != null ? r.bounds.center - t.position : Vector3.zero;
                var axis = Vector3.Cross(way, Vector3.up);
                if (axis.magnitude < way.magnitude * 0.25f) axis = p.transform.forward;
                axis.Normalize();
                var straight = t.rotation;
                t.rotation = Quaternion.AngleAxis(angle, axis) * straight;
                float deep = Deep(t), best = angle, least = deep;
                while (angle < MostBend && deep > -SandGap * 0.4f)
                {
                    angle += BendStep;
                    t.rotation = Quaternion.AngleAxis(angle, axis) * straight;
                    deep = Deep(t);
                    if (deep < least) { least = deep; best = angle; }
                }
                // One that can't get clear (it is under the belly) stays as flat as it gets, and the fish lies on it.
                if (deep > -SandGap * 0.4f) { angle = best; t.rotation = Quaternion.AngleAxis(angle, axis) * straight; }
                bent[part.uid] = angle;
            }
            // Anything that still can't get clear lifts the whole fish.
            float left = DeepInSand() + SandGap * 0.4f;
            if (left > 0f) p.transform.position += Vector3.up * left;
        }

        /// Where the fish is at a moment of the scene, and how hard it is swimming (0..1, for its tail and fins).
        public (Vector3 at, float swim) FishAt(Phase ph, float t)
        {
            if (ph == Phase.Swim)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / SwimTime));
                return (Vector3.Lerp(from, edge, k), 0.9f);
            }
            // Crawling: each heave pulls it forward quickly, then it rests a moment before the next.
            float u = Mathf.Clamp01(t / CrawlTime) * Heaves;
            int n = Mathf.Min(Heaves - 1, Mathf.FloorToInt(u));
            float inHeave = u - n;
            float pull = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(inHeave / 0.6f));
            float along = (n + pull) / Heaves;
            var flat = Vector3.Lerp(edge, land, along);
            flat.y = Bay.SeabedY(flat.x, flat.z) + game.player.Radius * 0.55f;
            // Out of the water it can't float: it sits on the sand, lifting a little with each heave.
            flat.y = Mathf.Max(flat.y, Mathf.Lerp(edge.y, land.y, along)) + Mathf.Sin(pull * Mathf.PI) * 0.25f;
            return (flat, inHeave < 0.6f ? 1f : 0.15f);
        }

        /// One frame of the scene (the game calls this while in the Ending mode).
        public void Step(float dt)
        {
            if (!Active || game == null) return;
            clock += dt;
            var p = game.player;
            var cam = game.cam.Cam;
            StepDrops(dt);
            switch (phase)
            {
                case Phase.Swim:
                case Phase.Crawl:
                {
                    var (at, swim) = FishAt(phase, clock);
                    var dir = phase == Phase.Swim ? edge - from : land - edge;
                    // On land it lies along the slope of the sand under it.
                    dir.y = 0f;
                    if (phase == Phase.Crawl)
                    {
                        dir = dir.normalized * p.body.Length * p.size * 0.5f;
                        dir.y = (Bay.SeabedY(at.x + dir.x, at.z + dir.z) - Bay.SeabedY(at.x - dir.x, at.z - dir.z)) * 0.5f;
                    }
                    if (dir.sqrMagnitude > 1e-4f)
                        p.transform.rotation = Quaternion.Slerp(p.transform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), 1f - Mathf.Exp(-5f * dt));
                    p.transform.position = at;
                    p.body.swim = swim;
                    p.body.Tick(dt * (phase == Phase.Crawl ? 0.8f : 1.2f));
                    p.body.Animate(p.clock += dt);
                    KeepOnSand(at, dt);
                    at = p.transform.position;
                    // The camera swings round to the side of the fish and follows it up the beach.
                    var side = Vector3.Cross(Vector3.up, (land - from).normalized).normalized;
                    var want = at + side * CamSide + Vector3.up * CamHeight - (land - from).normalized * 2f;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((phase == Phase.Swim ? clock : SwimTime) / CamSwing));
                    cam.transform.position = Vector3.Lerp(camFrom, want, k);
                    var look = Quaternion.LookRotation(at + Vector3.up * 0.4f - cam.transform.position);
                    cam.transform.rotation = Quaternion.Slerp(camFromRot, look, k);
                    if (phase == Phase.Swim && clock >= SwimTime) { phase = Phase.Crawl; clock = 0f; Splash(new Vector3(edge.x, Bay.WaterY + 0.05f, edge.z + 1f)); }
                    else if (phase == Phase.Crawl && clock >= CrawlTime) { phase = Phase.Fade; clock = 0f; Spork.Menu.MainMenu.Fetch(Spork.Gameplay.StageHandoff.CreatureScene); }
                    break;
                }
                case Phase.Fade:
                    p.body.swim = 0.05f;
                    p.body.Tick(dt * 0.5f);
                    p.transform.position = land;
                    p.body.Animate(p.clock += dt);
                    KeepOnSand(land, dt);
                    cover.enabled = true;
                    fade.color = new Color(0.04f, 0.06f, 0.1f, Mathf.Clamp01(clock / FadeTime));
                    if (clock >= FadeTime) GoOn();
                    break;
            }
        }

        /// A splash where the fish breaks out of the water: white drops flying up and falling back.
        void Splash(Vector3 at)
        {
            splashed = true;
            var rnd = new System.Random(5);
            for (int i = 0; i < 18; i++)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                d.name = "splash";
                CellAssets.Kill(d.GetComponent<Collider>());
                d.transform.SetParent(transform, false);
                d.transform.position = at + new Vector3((float)rnd.NextDouble() - 0.5f, 0f, (float)rnd.NextDouble() - 0.5f) * 1.2f;
                d.transform.localScale = Vector3.one * (0.12f + (float)rnd.NextDouble() * 0.14f);
                var r = d.GetComponent<Renderer>();
                if (CellAssets.part != null) r.sharedMaterial = CellAssets.part;
                CellAssets.Tint(r, new Color(0.9f, 0.97f, 1f));
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                drops.Add((d.transform, new Vector3(Mathf.Cos(a) * 1.6f, 3.5f + (float)rnd.NextDouble() * 2.5f, Mathf.Sin(a) * 1.6f)));
            }
        }

        void StepDrops(float dt)
        {
            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var (t, v) = drops[i];
                if (t == null) { drops.RemoveAt(i); continue; }
                v.y -= 9.8f * dt;
                t.position += v * dt;
                drops[i] = (t, v);
                if (t.position.y < Bay.SeabedY(t.position.x, t.position.z) - 0.2f || t.position.y < Bay.WaterY - 1.5f)
                {
                    CellAssets.Kill(t.gameObject);
                    drops.RemoveAt(i);
                }
            }
        }

        /// Ends the scene early and puts everything back (for the checks).
        public void Stop()
        {
            phase = Phase.None;
            leaving = false;
            foreach (var (t, _) in drops) if (t != null) CellAssets.Kill(t.gameObject);
            drops.Clear();
            fade.color = new Color(0.04f, 0.06f, 0.1f, 0f);
            cover.enabled = false;
            if (game != null) { game.hud.Show(true); game.cam.follow = true; }
        }

        /// On to the creature stage: the fish (and its DNA) go with it, and the creature stage turns it into a land creature.
        public void GoOn()
        {
            if (leaving || game == null) return;
            leaving = true;
            Spork.Menu.MainMenu.FreeMouse();
            Spork.Gameplay.StageHandoff.StoreFish(game.design, game.dna);
            Spork.Menu.MainMenu.Load(Spork.Gameplay.StageHandoff.CreatureScene);
        }

        void BuildCover()
        {
            var host = new GameObject("Shore fade");
            host.transform.SetParent(transform, false);
            cover = UiKit.MakeCanvas(host, 30);
            fade = UiKit.Box(cover.transform, "Fade", new Color(0.04f, 0.06f, 0.1f, 0f), null);
            fade.rectTransform.Fill(-800f); // oversized, so it covers any screen shape
            fade.raycastTarget = false;
            cover.enabled = false;
        }
    }
}

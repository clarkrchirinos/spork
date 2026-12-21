using System.Collections.Generic;
using Spork.Cell;
using Spork.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.FishStage
{
    /// The fish stage's ending: when the fish reaches the shore, the camera swings round to the side, the fish swims up
    /// into the shallows with a splash, then pulls itself up the purple grass beach in heaves of its fins. Then the
    /// screen fades and a card says the fish has crawled onto land, and after a moment (or Go on) the creature stage opens
    /// with this fish, which grows legs there. Main Menu goes back to the menu instead.
    public class ShoreCrawl : MonoBehaviour
    {
        public enum Phase { None, Swim, Crawl, Fade, Card }

        /// How long each part takes (seconds): swimming into the shallows, crawling up the beach, and the fade.
        public const float SwimTime = 2.2f, CrawlTime = 6f, FadeTime = 1.4f;
        /// How many heaves it takes to get up the beach.
        public const int Heaves = 6;
        /// How far up the sand (from the water's edge) the fish crawls: never past where the grass starts.
        public const float BeachReach = 10f;
        /// The camera: how far to the side and how high it sits, and how long it takes to swing round.
        public const float CamSide = 9f, CamHeight = 2.2f, CamSwing = 1.6f;
        public const string CardText = "Your fish has crawled onto land!\nNow it grows legs: on to the creature stage.";
        /// How long the card stays up before the creature stage opens by itself (Go on skips the wait).
        public const float CardHold = 3.5f;

        public Phase phase;
        public float clock;
        /// Where the fish starts, where it reaches the water's edge, and where it stops on the beach.
        public Vector3 from, edge, land;
        public Canvas card;
        public Image fade;
        public Text cardText;
        public Button menuButton, goOnButton;
        /// True once the creature stage has been asked for (so it only happens once).
        public bool leaving;
        public bool splashed;
        public readonly List<(Transform t, Vector3 v)> drops = new List<(Transform, Vector3)>();

        FishStageGame game;
        Vector3 camFrom;
        Quaternion camFromRot;

        public bool Active => phase != Phase.None;

        public void Init(FishStageGame g)
        {
            game = g;
            BuildCard();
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
                    dir.y = phase == Phase.Crawl ? (land.y - edge.y) : 0f;
                    if (dir.sqrMagnitude > 1e-4f)
                        p.transform.rotation = Quaternion.Slerp(p.transform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), 1f - Mathf.Exp(-5f * dt));
                    p.transform.position = at;
                    p.body.swim = swim;
                    p.body.Tick(dt * (phase == Phase.Crawl ? 0.8f : 1.2f));
                    p.body.Animate(p.clock += dt);
                    // The camera swings round to the side of the fish and follows it up the beach.
                    var side = Vector3.Cross(Vector3.up, (land - from).normalized).normalized;
                    var want = at + side * CamSide + Vector3.up * CamHeight - (land - from).normalized * 2f;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((phase == Phase.Swim ? clock : SwimTime) / CamSwing));
                    cam.transform.position = Vector3.Lerp(camFrom, want, k);
                    var look = Quaternion.LookRotation(at + Vector3.up * 0.4f - cam.transform.position);
                    cam.transform.rotation = Quaternion.Slerp(camFromRot, look, k);
                    if (phase == Phase.Swim && clock >= SwimTime) { phase = Phase.Crawl; clock = 0f; Splash(new Vector3(edge.x, Bay.WaterY + 0.05f, edge.z + 1f)); }
                    else if (phase == Phase.Crawl && clock >= CrawlTime) { phase = Phase.Fade; clock = 0f; }
                    break;
                }
                case Phase.Fade:
                    p.body.swim = 0.05f;
                    p.body.Tick(dt * 0.5f);
                    p.body.Animate(p.clock += dt);
                    card.enabled = true;
                    fade.color = new Color(0.04f, 0.06f, 0.1f, Mathf.Clamp01(clock / FadeTime));
                    if (clock >= FadeTime) ShowCard();
                    break;
                case Phase.Card:
                    if (clock >= CardHold) GoOn();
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
            cardText.transform.parent.gameObject.SetActive(false);
            card.enabled = false;
            if (game != null) { game.hud.Show(true); game.cam.follow = true; }
        }

        public bool CardShowing => card.enabled && cardText.transform.parent.gameObject.activeSelf;

        void ShowCard()
        {
            phase = Phase.Card;
            clock = 0f;
            fade.color = new Color(0.04f, 0.06f, 0.1f, 1f);
            cardText.transform.parent.gameObject.SetActive(true);
            Spork.Menu.MainMenu.FreeMouse();
        }

        /// On to the creature stage: the fish (and its DNA) go with it, and the creature stage turns it into a land creature.
        public void GoOn()
        {
            if (leaving || game == null) return;
            leaving = true;
            Spork.Gameplay.StageHandoff.StoreFish(game.design, game.dna);
            Spork.Menu.MainMenu.Load(Spork.Gameplay.StageHandoff.CreatureScene);
        }

        void BuildCard()
        {
            var host = new GameObject("Shore card");
            host.transform.SetParent(transform, false);
            card = UiKit.MakeCanvas(host, 30);
            fade = UiKit.Box(card.transform, "Fade", new Color(0.04f, 0.06f, 0.1f, 0f), null);
            fade.rectTransform.Fill(-800f); // oversized, so it covers any screen shape
            fade.raycastTarget = false;
            var box = UiKit.Box(card.transform, "Card", UiKit.Panel, UiKit.Round).rectTransform
                .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-330f, -130f), new Vector2(330f, 130f));
            cardText = UiKit.Label(box, CardText, 30, UiKit.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            cardText.rectTransform.Place(Vector2.zero, Vector2.one, new Vector2(24f, 80f), new Vector2(-24f, -20f));
            menuButton = UiKit.Btn(box, "Main menu", "Main Menu", 22, UiKit.Accent, UiKit.AccentInk,
                () => Spork.Menu.MainMenu.Load(Spork.Menu.MainMenu.SceneName));
            menuButton.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-230f, 22f), new Vector2(-10f, 74f));
            goOnButton = UiKit.Btn(box, "Go on", "Go on", 22, UiKit.Accent, UiKit.AccentInk, GoOn);
            goOnButton.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(10f, 22f), new Vector2(230f, 74f));
            box.gameObject.SetActive(false);
            card.enabled = false;
        }
    }
}

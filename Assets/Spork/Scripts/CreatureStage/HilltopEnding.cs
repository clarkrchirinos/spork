using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.TribeStage;
using Spork.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Spork.CreatureStage
{
    /// The end of the creature stage, when the brain bar is full. After a quick fade, the creature stands on the hilltop
    /// looking out over the island with its pack round it, while the camera rises and circles slowly. Night falls, lightning
    /// sets a tree beside it on fire, and it takes a burning branch in its mouth. Then the creature creator opens one last
    /// time, and its button (Light the fire!) goes on to the tribe stage.
    public class HilltopEnding : MonoBehaviour
    {
        public enum Phase { None, FadeIn, Scene, Night, Strike, Take, FadeOut, Creator, Leaving }

        public const float FirstFade = 0.8f, SceneTime = 6f, NightTime = 3f, StrikeTime = 2.2f, HoldTime = 1.6f, LastFade = 1.4f;
        /// The camera circles this far round (degrees) while rising from CamLow to CamHigh, this far out.
        public const float CamTurn = 70f, CamLow = 2.5f, CamHigh = 9f, CamFar = 10f;
        /// Pack friends stand this far from the creature, and the tree the lightning hits at most this far.
        public const float PackRing = 3.2f, TreeAway = 9f;
        const float TreeSize = 1.25f, FallTime = 0.55f, PickTime = 0.4f, TakeLimit = 6f;

        public Phase phase;
        public float clock;
        public Canvas card;
        public Image fade;
        public HoldToSkip skip;
        public Vector3 top;
        /// The tree beside the creature, how far it is on fire (0..1), and the branch that falls off it.
        public Vector3 treeAt, branchAt;
        public float burning;
        public bool holding;
        Transform tree, treeFlames, branch, branchFlames, bolt;
        Firelight glow;
        CreatureStageGame game;
        float yaw, all, reached = -1f;

        public bool Active => phase != Phase.None;
        /// The scene is over and the creator is open for the last time; and the button there that goes on.
        public bool CardShowing => phase == Phase.Creator && game.editor.IsOpen;
        public Button menuButton => game.editor.DoneButton;

        /// The time of day: sunset, then into the night.
        public float DayTime => phase == Phase.Night ? Mathf.Lerp(DayCycle.SunsetAt, DayCycle.MidnightAt, Smooth(clock / NightTime))
            : phase > Phase.Night ? DayCycle.MidnightAt : DayCycle.SunsetAt;

        static float Smooth(float k) => Mathf.SmoothStep(0f, 1f, k);

        public void Init(CreatureStageGame g)
        {
            game = g;
            var host = new GameObject("Ending screen");
            host.transform.SetParent(transform, false);
            card = UiKit.MakeCanvas(host, 30);
            fade = UiKit.Box(card.transform, "Fade", Color.clear, null);
            fade.rectTransform.Fill(-800f);
            fade.raycastTarget = false;
            skip = new HoldToSkip(card.transform);
            card.enabled = false;
        }

        /// The highest point of the island.
        public Vector3 Hilltop()
        {
            foreach (var (name, at, _) in game.island.places)
                if (name == "the hilltop") return new Vector3(at.x, Island.Height(at.x, at.z), at.z);
            return CreatureStageGame.NestFront;
        }

        public void Begin()
        {
            if (Active) return;
            // (Closing the game during the scene or in the creator comes back to here.)
            if (Gameplay.AutoSave.On) game.Save();
            game.mode = CreatureStageGame.Mode.Ending;
            if (game.social.Active) game.EndSocial();
            game.mating.Cancel();
            game.book.Show(false);
            game.hud.SetHint(null);
            game.hud.Show(false);
            game.cam.follow = false;
            game.player.velocity = Vector3.zero;
            game.player.move = Vector2.zero;
            card.enabled = true;
            skip.Reset();
            phase = Phase.FadeIn;
            clock = 0f;
        }

        /// On the hilltop: looking out (away from the island's middle), with the pack in a half ring behind.
        void StandOnTop()
        {
            top = Hilltop();
            var outward = new Vector3(top.x, 0f, top.z);
            if (outward.sqrMagnitude < 1f) outward = Vector3.forward;
            outward.Normalize();
            yaw = Quaternion.LookRotation(outward).eulerAngles.y;
            var p = game.player;
            p.transform.SetPositionAndRotation(top, Quaternion.Euler(0f, yaw, 0f));
            p.velocity = Vector3.zero;
            PlantTree();
            // The pack round it, clear of the tree and of each other, where the ground is about as high (rather behind it).
            var taken = new List<float> { Quaternion.LookRotation(new Vector3(treeAt.x - top.x, 0f, treeAt.z - top.z)).eulerAngles.y };
            foreach (var w in game.wild.pack)
            {
                float a = yaw + 180f, best = float.MaxValue, r = PackRing + w.Radius;
                for (float turn = -180f; turn < 180f; turn += 10f)
                {
                    var p1 = top + Quaternion.Euler(0f, yaw + turn, 0f) * Vector3.forward * r;
                    float bad = Mathf.Abs(Island.Height(p1.x, p1.z) - top.y) * 3f + (1f - Mathf.Abs(turn) / 180f);
                    foreach (float t in taken) bad += Mathf.Max(0f, 55f - Mathf.Abs(Mathf.DeltaAngle(t, yaw + turn))) * 0.2f;
                    if (bad >= best) continue;
                    best = bad;
                    a = yaw + turn;
                }
                taken.Add(a);
                var at = top + Quaternion.Euler(0f, a, 0f) * Vector3.forward * r;
                at.y = Island.Height(at.x, at.z);
                w.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                w.velocity = Vector3.zero;
                w.gameObject.SetActive(true);
            }
        }

        /// A tree a few steps from the creature, for the lightning: where there is room, and where the ground on the way there
        /// is the most even.
        void PlantTree()
        {
            float best = float.MaxValue;
            for (float away = 5.5f; away <= TreeAway; away += 0.5f)
                for (float turn = -180f; turn < 180f; turn += 10f)
                {
                    var dir = Quaternion.Euler(0f, yaw + turn, 0f) * Vector3.forward;
                    var at = top + dir * away;
                    at.y = Island.Height(at.x, at.z);
                    float steep = 0f, y = top.y;
                    for (float r = 1f; r <= away; r += 1f)
                    {
                        float h = Island.Height(top.x + dir.x * r, top.z + dir.z * r);
                        steep = Mathf.Max(steep, Mathf.Abs(h - y));
                        y = h;
                    }
                    float bad = steep * 3f + Mathf.Abs(at.y - top.y);
                    if (game.island.InObstacle(at, 2f, out _) || game.island.InObstacle(Vector3.Lerp(top, at, 0.5f), 1.2f, out _)) bad += 100f;
                    if (bad >= best) continue;
                    best = bad;
                    treeAt = at;
                }
            tree = game.island.Tree(treeAt, 2, TreeSize, 3);
            branchAt = treeAt + (top - treeAt).normalized * 2.2f;
            branchAt.y = Island.Height(branchAt.x, branchAt.z) + 0.12f;
        }

        void Next(Phase p) { phase = p; clock = 0f; }

        public void Step(float dt) => Step(dt, HoldToSkip.Holding);

        public void Step(float dt, bool held)
        {
            if (phase == Phase.None || phase >= Phase.Creator) return;
            clock += dt;
            all += dt;
            if (phase < Phase.FadeOut && top != Vector3.zero && skip.Step(dt, held)) Next(Phase.FadeOut);
            switch (phase)
            {
                case Phase.FadeIn:
                    SetFade(clock < FirstFade * 0.5f ? clock / (FirstFade * 0.5f) : 1f - (clock - FirstFade * 0.5f) / (FirstFade * 0.5f));
                    if (clock >= FirstFade * 0.5f && top == Vector3.zero) StandOnTop();
                    if (clock >= FirstFade) { Next(Phase.Scene); SetFade(0f); }
                    break;
                case Phase.Scene:
                    if (clock >= SceneTime) Next(Phase.Night);
                    break;
                case Phase.Night:
                    if (clock >= NightTime) { Next(Phase.Strike); Strike(); }
                    break;
                case Phase.Strike:
                    StepStrike(dt);
                    if (clock >= StrikeTime) Next(Phase.Take);
                    break;
                case Phase.Take:
                    StepTake(dt);
                    break;
                case Phase.FadeOut:
                    SetFade(Mathf.Max(fade.color.a, clock / LastFade));
                    if (clock >= LastFade) { LastVisit(); return; }
                    break;
            }
            if (phase == Phase.FadeIn && top == Vector3.zero) return;
            Animate(dt);
        }

        // ---------- The lightning ----------

        void Strike()
        {
            float crown = Island.TrunkHeight(2, TreeSize);
            var from = treeAt + Vector3.up * crown;
            bolt = new GameObject("lightning").transform;
            bolt.SetParent(transform, false);
            bolt.position = from;
            Village.Piece(bolt, "bolt", MeshKit.Cached("lightningBolt", b =>
            {
                // Jagged, thinner towards the tree, with a few side branches.
                var rnd = new System.Random(4);
                float R() => (float)rnd.NextDouble() * 2f - 1f;
                void Line(Vector3 a, Vector3 c, float r0, float r1) => MeshKit.Cone(b, Matrix4x4.TRS(a, Quaternion.LookRotation(c - a), Vector3.one), 5, r0, (c - a).magnitude, r1);
                var p = Vector3.zero;
                for (int i = 0; i < 36; i++)
                {
                    var q = new Vector3((i % 2 == 0 ? 0.45f : -0.3f) + R() * 0.45f + i * 0.12f, (i + 1) * (1f + 0.02f * i), R() * 0.7f);
                    Line(p, q, 0.05f + i * 0.004f, 0.054f + i * 0.004f);
                    if (i % 5 == 3)
                    {
                        // A thin side branch, going down and away.
                        var s = q;
                        float way = i % 2 == 0 ? 1f : -1f;
                        for (int k = 0; k < 4; k++)
                        {
                            var u = s + new Vector3(way * (0.5f + k % 2 * 0.5f), -0.75f - k % 2 * 0.3f, R() * 0.5f);
                            Line(s, u, 0.036f - k * 0.008f, 0.028f - k * 0.008f);
                            s = u;
                        }
                    }
                    p = q;
                }
            }), CellAssets.glow, new Color(1.6f, 1.75f, 2.4f));
            treeFlames = new GameObject("tree fire").transform;
            treeFlames.SetParent(transform, false);
            treeFlames.position = from;
            for (int i = 0; i < 4; i++)
            {
                var f = Firelight.Flames(treeFlames);
                f.localPosition = i == 0 ? new Vector3(0f, 1f, 0f) : new Vector3(Mathf.Cos(i * 2.1f) * 1.3f, 0.2f + i * 0.12f, Mathf.Sin(i * 2.1f) * 1.3f);
            }
            branch = Firelight.Branch(transform, out branchFlames);
            branch.localScale = Vector3.one * game.player.size;
            glow = new Firelight(transform);
        }

        void StepStrike(float dt)
        {
            // Two flashes, the second one fainter, both fading softly.
            float flash = Mathf.Max(0.62f * Mathf.Exp(-clock * 5f), clock > 0.32f ? 0.3f * Mathf.Exp(-(clock - 0.32f) * 5f) : 0f);
            fade.color = new Color(0.9f, 0.94f, 1f, flash < 0.01f ? 0f : flash);
            bool lit = clock < 0.16f || clock > 0.32f && clock < 0.42f;
            if (bolt.gameObject.activeSelf != lit) bolt.gameObject.SetActive(lit);
            burning = Mathf.Clamp01(clock / 1.2f);
            // The branch breaks off and falls.
            float k = Mathf.Clamp01((clock - 0.5f) / FallTime);
            var high = Vector3.Lerp(treeAt, branchAt, 0.7f) + Vector3.up * Island.TrunkHeight(2, TreeSize);
            branch.SetPositionAndRotation(Vector3.Lerp(high, branchAt, k * k), Quaternion.Euler(0f, yaw + 150f, (1f - k) * 200f));
        }

        // ---------- The branch ----------

        void StepTake(float dt)
        {
            burning = 1f;
            fade.color = Color.clear;
            var p = game.player;
            var way = branchAt - p.transform.position;
            way.y = 0f;
            // It stops where its mouth is over the branch.
            var mouth = p.body.MouthPoint - p.transform.position;
            float reach = Mathf.Max(0.5f, new Vector2(mouth.x, mouth.z).magnitude), left = way.magnitude - reach;
            float speed = 0f;
            if (reached < 0f)
            {
                if (left <= 0.05f || clock > TakeLimit) reached = clock;
                else
                {
                    speed = Mathf.Min(3f * p.size, left * 4f + 0.3f);
                    var to = p.transform.position + way.normalized * (speed * dt);
                    to.y = Island.Height(to.x, to.z);
                    p.transform.position = to;
                }
                if (way.sqrMagnitude > 0.01f) p.transform.rotation = Quaternion.RotateTowards(p.transform.rotation, Quaternion.LookRotation(way), 240f * dt);
            }
            walking = speed;
            if (reached < 0f) return;
            if (!holding && clock >= reached + 0.25f)
            {
                holding = true;
                p.body.MouthVisual?.Act(p.clock);
            }
            if (clock >= reached + HoldTime + PickTime) Next(Phase.FadeOut);
        }

        float walking, lifted;

        void Animate(float dt)
        {
            var p = game.player;
            p.body.walk = Mathf.Clamp01(walking / Mathf.Max(0.1f, p.stats.speed));
            p.body.Tick(dt, walking / p.size);
            p.body.Animate(all);
            walking = 0f;
            foreach (var w in game.wild.pack)
            {
                w.body.walk = 0f;
                w.body.Tick(dt, 0f);
                w.body.Animate(all + w.seed);
            }
            if (branch != null)
            {
                if (!holding) Firelight.Burn(branch, branchFlames, all);
                else
                {
                    // Up from the ground into its mouth.
                    lifted = Mathf.Min(1f, lifted + dt / PickTime);
                    Firelight.Hold(branch, branchFlames, p.body, p.size, all);
                    if (lifted < 1f) branch.position = Vector3.Lerp(branchAt, branch.position, Smooth(lifted));
                }
                int i = 0;
                foreach (Transform f in treeFlames) Firelight.Flicker(f, all + i * 1.3f, burning * (i++ == 0 ? 1.5f : 1.05f));
                glow.Set(treeAt + Vector3.up * (Island.TrunkHeight(2, TreeSize) + 1f), 1f, burning * 1.3f, all);
            }
            PlaceCamera();
        }

        void PlaceCamera()
        {
            var c = game.cam.Cam;
            if (c == null) return;
            var p = game.player;
            float k = phase == Phase.Scene ? Smooth(clock / SceneTime) : phase == Phase.FadeIn ? 0f : 1f;
            // From in front of the creature, swinging round to the side as it rises.
            float a = yaw + 180f + 160f - CamTurn * k;
            var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
            var from = top + dir * Mathf.Lerp(CamFar * 0.6f, CamFar, k) * p.size + Vector3.up * Mathf.Lerp(CamLow, CamHigh, k);
            var look = top + Vector3.up * (1.2f * p.size);
            if (phase >= Phase.Night)
            {
                // Then down again beside the two of them, the creature and the tree.
                float n = phase == Phase.Night ? Smooth(clock / NightTime) : 1f;
                var mid = (top + treeAt) * 0.5f;
                var side = Vector3.Cross(Vector3.up, treeAt - top).normalized;
                if (Vector3.Dot(side, from - mid) < 0f) side = -side;
                var low = mid + side * 11.5f;
                low.y = Mathf.Max(mid.y + 2.6f, Island.Height(low.x, low.z) + 1.8f);
                from = Vector3.Lerp(from, low, n);
                look = Vector3.Lerp(look, mid + Vector3.up * 2.4f, n);
            }
            from.y = Mathf.Max(from.y, Island.Height(from.x, from.z) + 1f);
            c.transform.position = from;
            c.transform.LookAt(look);
        }

        void SetFade(float a) => fade.color = new Color(0.04f, 0.06f, 0.1f, Mathf.Clamp01(a));

        // ---------- The last visit to the creator ----------

        void LastVisit()
        {
            Next(Phase.Creator);
            Clear();
            SetFade(0f);
            card.enabled = false;
            game.OpenEditor(false, true);
        }

        /// The creator's Light the fire!: the creature, what DNA is left, its island and its pack go on to the tribe stage.
        public void LightTheFire()
        {
            Next(Phase.Leaving);
            game.mode = CreatureStageGame.Mode.Transition;
            card.enabled = true;
            SetFade(1f);
            CreatureHall.Keep(game.design);
            var pack = new List<SpeciesEntry>();
            foreach (var w in game.wild.pack) if (w.entry != null) pack.Add(w.entry);
            Gameplay.StageHandoff.StoreTribe(game.design, game.dna, Island.Map, pack);
            Spork.Menu.MainMenu.Load(Gameplay.StageHandoff.TribeScene);
        }

        void Clear()
        {
            foreach (var t in new[] { tree, treeFlames, branch, bolt }) if (t != null) CellAssets.Kill(t.gameObject);
            tree = treeFlames = branch = bolt = null;
            var lamp = GetComponentInChildren<Light>();
            if (lamp != null) CellAssets.Kill(lamp.gameObject);
            glow = null;
            burning = lifted = 0f;
            reached = -1f;
            holding = false;
            Firelight.Dark();
        }

        void OnDestroy() => Firelight.Dark();

        /// Ends the scene early and puts everything back (for the checks).
        public void Stop()
        {
            phase = Phase.None;
            top = Vector3.zero;
            Clear();
            SetFade(0f);
            card.enabled = false;
            if (game != null) { game.hud.Show(true); game.cam.follow = true; game.mode = CreatureStageGame.Mode.Walking; }
        }
    }
}

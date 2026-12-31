using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.Gameplay
{
    /// Spark organs. A cell with one builds up a charge; when a cell that isn't a friend touches it (bumping into it
    /// or biting it), the charge goes off: the other cell is hurt, electric sparks dance all over it for a moment,
    /// and the shock sound plays. Then the organ needs a moment to charge up again.
    /// The player's spark shocks wild creatures; a wild creature's spark shocks the player. Friends never shock.
    public class SparkShocks : MonoBehaviour
    {
        /// How long the organ takes to charge up again, how long the sparks dance, how close counts as touching
        /// (beyond the two bodies, times the shocker's size), and how much a shock hurts a creature (per spark organ).
        public const float Charge = 3f, ShockTime = 0.8f, Reach = 0.35f, CreatureDamage = 18f;
        /// How many bolts crackle over a shocked cell at once, and how many kinks each one has.
        public const int Bolts = 7, Kinks = 4;
        /// How often the bolts jump to new places (seconds).
        public const float Flicker = 0.06f;
        public static readonly Color Spark = new Color(1f, 0.95f, 0.55f, 1f), SparkGlow = new Color(1f, 0.86f, 0.3f, 0.8f);

        public class Zap
        {
            public Transform target;
            public CellBody body;
            public float age, nextFlicker;
            public Transform root, glow;
            public Renderer glowR;
            public readonly List<(Transform t, Renderer r)> pieces = new List<(Transform, Renderer)>();
        }

        public readonly List<Zap> zaps = new List<Zap>();
        readonly Dictionary<Component, float> ready = new Dictionary<Component, float>();
        CellStageGame game;
        float clock;
        /// How many shocks have gone off (for the checks).
        public int shocks;

        public void Init(CellStageGame g) => game = g;

        void Update()
        {
            if (game == null || game.mode != CellStageGame.Mode.Swimming) return;
            Step(Time.deltaTime);
        }

        /// Lets off any charged spark organ that is touching an enemy, and moves the dancing sparks on.
        public void Step(float dt)
        {
            clock += dt;
            var player = game.player;
            var spawner = game.creatures;
            if (player != null && player.health > 0f && spawner != null)
            {
                // (Backwards: a creature the shock kills leaves the list.)
                for (int i = spawner.creatures.Count - 1; i >= 0; i--)
                {
                    if (i >= spawner.creatures.Count) continue;
                    var c = spawner.creatures[i];
                    if (c == null || !c.Alive || c.kin) continue;
                    if (!Touching(player.transform, player.body, c.transform, c.body)) continue;
                    // The player's organ shocks the creature...
                    if (player.stats.spark > 0f && Ready(player))
                    {
                        Fire(player, c.transform, c.body);
                        c.Hurt(CreatureDamage * player.stats.spark, player.transform.position);
                    }
                    // ...and the creature's shocks the player.
                    if (c.Alive && c.stats.spark > 0f && Ready(c))
                    {
                        Fire(c, player.transform, player.body);
                        player.Hurt(0f, c.transform.position);
                    }
                    if (player.health <= 0f) break;
                }
            }
            for (int i = zaps.Count - 1; i >= 0; i--)
            {
                var z = zaps[i];
                z.age += dt;
                if (z.age >= ShockTime || z.target == null)
                {
                    if (z.root != null) CellAssets.Kill(z.root.gameObject);
                    zaps.RemoveAt(i);
                    continue;
                }
                Show(z);
            }
        }

        static bool Touching(Transform a, CellBody ab, Transform b, CellBody bb)
        {
            var d = a.position - b.position;
            d.y = 0f;
            // Their real outlines, on the side facing each other.
            return d.magnitude < ab.EdgeToward(d) + bb.EdgeToward(-d) + Reach * Mathf.Max(a.localScale.x, b.localScale.x);
        }

        bool Ready(Component who) => !ready.TryGetValue(who, out var at) || clock >= at;

        void Fire(Component from, Transform target, CellBody body)
        {
            ready[from] = clock + Charge;
            shocks++;
            game.sounds?.Shock(target.position);
            // A cell already crackling gets fresh sparks rather than a second set.
            var old = zaps.Find(z => z.target == target);
            if (old != null) { old.age = 0f; return; }
            zaps.Add(MakeZap(target, body));
        }

        Zap MakeZap(Transform target, CellBody body)
        {
            var z = new Zap { target = target, body = body, root = new GameObject("Shock sparks").transform };
            z.root.SetParent(transform, false);
            var mat = game.blobMaterial;
            if (mat == null) return z;
            // A soft yellow flash over the whole cell, under the bolts.
            z.glow = Quad(z.root, "shock glow", mat, 1f, 0.15f, out z.glowR);
            for (int b = 0; b < Bolts; b++)
                for (int k = 0; k < Kinks; k++)
                {
                    var t = Quad(z.root, "spark", mat, 0.2f, 0f, out var r);
                    z.pieces.Add((t, r));
                }
            Show(z);
            return z;
        }

        static Transform Quad(Transform parent, string name, Material mat, float softness, float wobble, out Renderer r)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = FoodSpawner.Quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var mpb = new MaterialPropertyBlock();
            mpb.SetFloat("_Softness", softness);
            mpb.SetFloat("_Wobble", wobble);
            mr.SetPropertyBlock(mpb);
            r = mr;
            return go.transform;
        }

        /// Puts the sparks over the cell: every Flicker seconds each bolt jumps to a new zigzag between two random
        /// spots on the cell, all of it fading as the shock wears off.
        void Show(Zap z)
        {
            if (z.target == null || z.body == null) return;
            float s = z.target.localScale.x;
            float rad = z.body.Radius * s, top = z.body.H * s;
            var c = z.target.position;
            float fade = 1f - Mathf.Clamp01((z.age - ShockTime * 0.6f) / (ShockTime * 0.4f));
            var cam = game.cam != null ? game.cam.Cam : Camera.main;
            var camFwd = cam != null ? cam.transform.forward : Vector3.down;
            if (z.glow != null)
            {
                z.glow.position = c + Vector3.up * (top + 0.05f);
                z.glow.rotation = cam != null ? cam.transform.rotation : Quaternion.Euler(90f, 0f, 0f);
                z.glow.localScale = Vector3.one * rad * 2.6f * (1f + Mathf.Sin(z.age * 40f) * 0.08f);
                CellAssets.Tint(z.glowR, new Color(SparkGlow.r, SparkGlow.g, SparkGlow.b, SparkGlow.a * fade * (0.7f + 0.3f * Random.value)));
            }
            if (z.pieces.Count == 0) return;
            bool jump = z.age >= z.nextFlicker;
            if (jump) z.nextFlicker = z.age + Flicker;
            for (int b = 0; b < Bolts; b++)
            {
                if (!jump) break;
                // A bolt runs between two spots over the cell, kinking about on the way.
                Vector3 Spot() { var p = Random.insideUnitCircle * rad * 0.95f; return c + new Vector3(p.x, top * Random.Range(0.6f, 1.15f), p.y); }
                var from = Spot();
                var to = Spot();
                if ((to - from).magnitude < rad * 0.5f) to = from + (to - from).normalized * rad * 0.5f;
                var prev = from;
                var across = Vector3.Cross(to - from, Vector3.up).normalized;
                for (int k = 0; k < Kinks; k++)
                {
                    float u = (k + 1f) / Kinks;
                    var next = k == Kinks - 1 ? to : Vector3.Lerp(from, to, u) + across * Random.Range(-0.3f, 0.3f) * rad * 0.6f;
                    var (t, _) = z.pieces[b * Kinks + k];
                    var seg = next - prev;
                    t.position = (prev + next) * 0.5f;
                    t.rotation = Quaternion.LookRotation(camFwd, seg.sqrMagnitude > 1e-6f ? seg.normalized : Vector3.forward);
                    t.localScale = new Vector3(0.14f * s * Random.Range(0.8f, 1.4f), seg.magnitude + 0.06f * s, 1f);
                    prev = next;
                }
            }
            // Each bolt flickers on and off a little, all of them fading out together at the end.
            for (int i = 0; i < z.pieces.Count; i++)
            {
                var (_, r) = z.pieces[i];
                float flick = (i / Kinks + Mathf.FloorToInt(z.age / Flicker)) % 3 == 0 ? 0.55f : 1f;
                CellAssets.Tint(r, new Color(Spark.r, Spark.g, Spark.b, fade * flick));
            }
        }

        /// Takes every spark away (a new level).
        public void Clear()
        {
            foreach (var z in zaps) if (z.root != null) CellAssets.Kill(z.root.gameObject);
            zaps.Clear();
            ready.Clear();
        }
    }
}

using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.Gameplay
{
    /// Call Mate: the player's cell sings out (pink waves from its mouths), a cell just like it turns up close by with
    /// hearts spinning round its head and slowly swims over. When they touch it lays an egg and swims off, the camera
    /// zooms into the egg and the cell editor opens. When the editor closes, the player's new cell hatches from the egg.
    public class Courtship : MonoBehaviour
    {
        public enum Phase { None, Approach, Leaving, Hatching, GivingUp }

        /// How far from the player the mate turns up (times the player's size), how fast it swims over and away,
        /// and how long it keeps trying to reach the player before it gives up.
        public const float SpawnDistance = 16f, ApproachSpeed = 1.6f, LeaveSpeed = 3.2f, GiveUpTime = 30f;
        /// After the egg: how long the zoom into it takes, when the screen starts washing over, and when the editor opens.
        public const float ZoomTime = 3.2f, FadeFrom = 2.6f, EditorAt = 3.4f;
        /// How close the camera ends up on the egg (1 = the normal view).
        public const float EggCloseUp = 0.3f;
        /// Hearts round the mate's head: how many, how fast they spin (degrees a second) and how big they are.
        public const int Hearts = 5;
        public const float HeartSpin = 140f, HeartSize = 0.62f;
        public static readonly Color Wash = new Color(1f, 0.9f, 0.96f);
        /// The soft shadow under the hearts and the egg.
        public static readonly Color Shade = new Color(0f, 0.12f, 0.14f, 0.35f);
        /// When the egg is laid, every creature this close (times the player's size) swims away from it for this long.
        public const float ScareRadius = 30f, ScareTime = 6f;
        /// The new cell hatches in the middle of the pool, and everything within this distance of the middle is cleared away.
        public const float ClearRadius = 20f;

        public Phase phase;
        public Transform mate, egg;
        public CellBody mateBody;
        public readonly List<Transform> hearts = new List<Transform>();
        /// Time in the current phase.
        public float clock;
        /// The last pink waves (for checks).
        public RoarLines waves;

        CellStageGame game;
        Material heartMat, eggMat;
        Vector3 mateVelocity;

        public bool Active => phase != Phase.None;

        public void Init(CellStageGame g)
        {
            game = g;
            if (g.bubbleMaterial != null)
            {
                heartMat = new Material(g.bubbleMaterial) { name = "Heart" };
                heartMat.SetTexture("_BaseMap", HeartTexture());
                heartMat.SetFloat("_ShadeStrength", 0f);
                heartMat.SetFloat("_Glass", 0f);
                heartMat.SetFloat("_EdgeLight", 0f);
                heartMat.SetColor("_ShadowColor", Shade);
                heartMat.SetFloat("_Highlight", 0f);
                heartMat.SetFloat("_RimDark", 0f);
                eggMat = new Material(g.bubbleMaterial) { name = "Egg" };
                eggMat.SetTexture("_BaseMap", EggTexture());
                eggMat.SetFloat("_ShadeStrength", 0f);
                eggMat.SetFloat("_Glass", 0f);
                eggMat.SetFloat("_EdgeLight", 0f);
                eggMat.SetColor("_ShadowColor", Shade);
                eggMat.SetFloat("_Highlight", 0f);
                eggMat.SetFloat("_RimDark", 0f);
                eggMat.SetColor("_BaseColor", Color.white);
            }
        }

        /// The player pressed Call Mate. Returns false if a mate is already on its way (or it's not the time for one).
        public bool Call()
        {
            if (Active || game.mode != CellStageGame.Mode.Swimming) return false;
            var player = game.player;
            if (game.sounds != null) game.sounds.MateCall();
            waves = RoarLines.Make(player.body, player.transform, game.blobMaterial, Time.time, RoarLines.Pink, "Mating call waves");
            SpawnMate();
            phase = Phase.Approach;
            clock = 0f;
            game.hud.Toast("A mate heard your call! It's swimming over to you.");
            return true;
        }

        void SpawnMate()
        {
            var player = game.player;
            float s = player.transform.localScale.x;
            // Somewhere close by, in the pool, not on top of anything solid if it can help it.
            Vector3 at = player.transform.position + player.transform.forward * SpawnDistance * s;
            for (int tries = 0; tries < 24; tries++)
            {
                var dir = Quaternion.Euler(0f, tries * 37f + Random.Range(0f, 20f), 0f) * player.transform.forward;
                var p = player.transform.position + dir * SpawnDistance * s;
                p.y = 0f;
                if (p.magnitude > PlayerCell.ArenaRadius - 3f) continue;
                at = p;
                if (game.obstacles == null || !game.obstacles.obstacles.Exists(o => o != null && o.gameObject.activeSelf && (o.transform.position - p).magnitude < o.radius + 2f * s)) break;
            }
            if (at.magnitude > PlayerCell.ArenaRadius - 3f) at = at.normalized * (PlayerCell.ArenaRadius - 3f);

            var go = new GameObject("Mate");
            go.transform.SetParent(transform, false);
            mate = go.transform;
            mateBody = go.AddComponent<CellBody>();
            mateBody.Build(game.design.Clone());
            mate.localScale = Vector3.one * s;
            var toPlayer = player.transform.position - at;
            toPlayer.y = 0f;
            mate.SetPositionAndRotation(at, Quaternion.LookRotation(toPlayer.sqrMagnitude > 1e-4f ? toPlayer : Vector3.forward));
            mateVelocity = Vector3.zero;

            hearts.Clear();
            for (int i = 0; i < Hearts; i++)
            {
                var h = new GameObject("heart").transform;
                h.SetParent(mate, false);
                h.gameObject.AddComponent<MeshFilter>().sharedMesh = FoodSpawner.Quad;
                var r = h.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial = heartMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                h.localScale = Vector3.one * HeartSize;
                hearts.Add(h);
            }
            SpinHearts();
        }

        /// Where the mate's head is, in its own space: near the front of its body, a little above it.
        public Vector3 Head => new Vector3(0f, 1.4f, mateBody != null ? mateBody.L * 0.6f : 0.6f);

        void SpinHearts()
        {
            if (mate == null || mateBody == null) return;
            float ring = Mathf.Max(0.65f, mateBody.W * 0.75f);
            var cam = game.cam != null ? game.cam.Cam : null;
            for (int i = 0; i < hearts.Count; i++)
            {
                float a = (clock * HeartSpin + i * 360f / hearts.Count) * Mathf.Deg2Rad;
                hearts[i].localPosition = Head + new Vector3(Mathf.Cos(a) * ring, Mathf.Sin(clock * 3f + i) * 0.12f, Mathf.Sin(a) * ring * 0.8f);
                // Each heart faces the camera, with a little rock as it goes round.
                if (cam != null) hearts[i].rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, Mathf.Sin(clock * 4f + i * 1.3f) * 14f);
            }
        }

        void Update() => Step(Time.deltaTime);

        /// One frame, dt seconds long.
        public void Step(float dt)
        {
            if (game == null || phase == Phase.None) return;
            switch (phase)
            {
                case Phase.Approach:
                    if (game.mode != CellStageGame.Mode.Swimming) return;
                    clock += dt;
                    Approach(dt);
                    break;
                case Phase.Leaving:
                    clock += dt;
                    Leave(dt);
                    break;
                case Phase.GivingUp:
                    if (game.mode != CellStageGame.Mode.Swimming) return;
                    clock += dt;
                    SwimAway(dt);
                    if (clock > 3f) RemoveMate();
                    if (mate == null) phase = Phase.None;
                    break;
            }
            SpinHearts();
            FaceCamera(egg);
        }

        /// The radius the two cells touch at.
        float TouchDistance()
        {
            var p = game.player;
            return (p.body.Radius * p.transform.localScale.x + mateBody.Radius * mate.localScale.x) * 0.8f * 1.05f;
        }

        void Approach(float dt)
        {
            var player = game.player;
            var to = player.transform.position - mate.position;
            to.y = 0f;
            float gap = to.magnitude;
            if (gap <= TouchDistance())
            {
                LayEgg();
                return;
            }
            if (clock > GiveUpTime)
            {
                phase = Phase.GivingUp;
                clock = 0f;
                game.hud.Toast("Your mate couldn't reach you and swam away.");
                return;
            }
            Swim(to / Mathf.Max(gap, 1e-4f), ApproachSpeed, dt);
        }

        void Swim(Vector3 dir, float speed, float dt)
        {
            float s = mate.localScale.x;
            if (game.obstacles != null) dir = game.obstacles.Steer(mate.position, dir, mateBody.Radius * s * 0.8f);
            mateVelocity = Vector3.Lerp(mateVelocity, dir * speed * s, 1f - Mathf.Exp(-2.5f * dt));
            var pos = mate.position + mateVelocity * dt;
            pos.y = 0f;
            if (pos.magnitude > PlayerCell.ArenaRadius) pos = pos.normalized * PlayerCell.ArenaRadius;
            mate.position = pos;
            if (mateVelocity.sqrMagnitude > 0.01f) mate.rotation = CellStats.Turn(mate.rotation, mateVelocity, 200f, dt);
            mateBody.swim = Mathf.Clamp01(mateVelocity.magnitude / Mathf.Max(0.1f, speed * s));
        }

        void SwimAway(float dt)
        {
            if (mate == null) return;
            var away = mate.position - game.player.transform.position;
            away.y = 0f;
            Swim(away.sqrMagnitude > 1e-4f ? away.normalized : mate.forward, LeaveSpeed, dt);
        }

        /// They touched: the mate lays an egg where it is and turns to swim away, and the camera starts zooming in.
        void LayEgg()
        {
            egg = MakeEgg(mate.position, game.player.transform.localScale.x).transform;
            egg.SetParent(transform, true);
            // The hearts are done with once the egg is laid.
            foreach (var h in hearts) if (h != null) CellAssets.Kill(h.gameObject);
            hearts.Clear();
            // Every creature round about swims away from the egg.
            if (game.creatures != null)
                foreach (var c in game.creatures.creatures)
                    if (c != null && (c.transform.position - egg.position).magnitude < ScareRadius * game.player.transform.localScale.x)
                        c.Scare(egg.position, ScareTime);
            phase = Phase.Leaving;
            clock = 0f;
            game.mode = CellStageGame.Mode.Transition;
            game.player.body.swim = 0f;
            game.cam.target = egg;
        }

        /// The egg's colours: light yellow in the middle, darker yellow round the edge.
        public static readonly Color EggMiddle = new Color(1f, 0.96f, 0.62f), EggEdge = new Color(0.9f, 0.62f, 0.08f);
        /// How wide the egg is, as a share of the player's size.
        public const float EggSize = 1.1f;

        /// The egg: a flat round circle, light yellow in the middle shading to darker yellow at the edge, facing the camera.
        GameObject MakeEgg(Vector3 at, float size)
        {
            var go = new GameObject("Egg");
            go.transform.position = at + Vector3.up * 0.3f;
            var card = new GameObject("shell");
            card.transform.SetParent(go.transform, false);
            card.transform.localScale = Vector3.one * EggSize * size;
            card.AddComponent<MeshFilter>().sharedMesh = FoodSpawner.Quad;
            var r = card.AddComponent<MeshRenderer>();
            r.sharedMaterial = eggMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            FaceCamera(go.transform);
            return go;
        }

        void FaceCamera(Transform t)
        {
            var cam = game != null && game.cam != null ? game.cam.Cam : null;
            if (t != null && cam != null) t.rotation = cam.transform.rotation;
        }

        static Texture2D eggTexture;

        /// A round disc: light yellow in the middle, darker yellow toward the edge, with a soft rim.
        public static Texture2D EggTexture()
        {
            if (eggTexture != null) return eggTexture;
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Egg" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f, d = Mathf.Sqrt(u * u + v * v);
                    var c = Color.Lerp(EggMiddle, EggEdge, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.97f, d)));
                    c.a = Mathf.Clamp01((1f - d) * 40f);
                    px[y * n + x] = c;
                }
            t.SetPixels(px);
            t.Apply();
            return eggTexture = t;
        }

        void Leave(float dt)
        {
            SwimAway(dt);
            float k = Mathf.Clamp01(clock / ZoomTime);
            game.cam.closeUp = Mathf.Lerp(1f, EggCloseUp, k * k * (3f - 2f * k));
            game.hud.SetFade(Wash, Mathf.InverseLerp(FadeFrom, EditorAt, clock));
            if (clock < EditorAt) return;
            // Into the editor: the mate is gone, the view goes back to normal, and the egg waits for the new cell.
            RemoveMate();
            game.cam.closeUp = 1f;
            game.cam.target = game.player.transform;
            game.hud.SetFade(Wash, 0f);
            phase = Phase.Hatching;
            clock = 0f;
            game.EnterEditor();
        }

        /// The editor closed: the player's new cell hatches out of the egg.
        public void Hatch()
        {
            if (phase != Phase.Hatching) return;
            if (egg != null) CellAssets.Kill(egg.gameObject);
            egg = null;
            // The new cell comes out in the middle of the pool, with the space round it cleared.
            game.player.transform.position = Vector3.zero;
            ClearMiddle();
            game.cam.Snap();
            game.safeUntil = Time.time + CellStageGame.SafeTime;
            phase = Phase.None;
            game.hud.Toast("Your new cell hatched from the egg!");
        }

        /// Clears everything near the middle of the pool: wild creatures leave (and come back later, somewhere else),
        /// the player's own kind and the obstacles move away.
        public void ClearMiddle()
        {
            float clear = ClearRadius * game.player.transform.localScale.x;
            if (game.creatures != null)
                foreach (var c in game.creatures.creatures.ToArray())
                {
                    if (c == null || c.transform.position.magnitude > clear) continue;
                    if (c.kin) game.creatures.MoveAway(c, Vector3.zero, clear);
                    else game.creatures.Remove(c);
                }
            if (game.obstacles != null)
                foreach (var o in game.obstacles.obstacles)
                    if (o != null && !o.popped && o.transform.position.magnitude < clear + o.radius)
                        game.obstacles.Relocate(o, Vector3.zero, clear);
        }

        void RemoveMate()
        {
            if (mate != null) CellAssets.Kill(mate.gameObject);
            mate = null;
            mateBody = null;
            hearts.Clear();
        }

        /// Called when something else takes over (the player dies, swims up a zone): everything is cleared away.
        public void Cancel()
        {
            RemoveMate();
            if (egg != null) CellAssets.Kill(egg.gameObject);
            egg = null;
            if (game != null && game.cam != null)
            {
                game.cam.closeUp = 1f;
                game.cam.target = game.player.transform;
            }
            phase = Phase.None;
            clock = 0f;
        }

        static Texture2D heartTexture;

        /// A soft pink heart with a pale shine, drawn in code.
        public static Texture2D HeartTexture()
        {
            if (heartTexture != null) return heartTexture;
            const int n = 128, fine = 5;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "Heart" };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // The heart curve (x^2 + y^2 - 1)^3 - x^2 y^3 <= 0, centred and scaled to fill the square.
                    float u = (x + 0.5f) / n * 2.6f - 1.3f, v = (y + 0.5f) / n * 2.6f - 1.45f;
                    // How much of this pixel is inside it, from a grid of points: a smooth edge all the way round.
                    int inside = 0;
                    for (int j = 0; j < fine * fine; j++)
                    {
                        float p = u + ((j % fine + 0.5f) / fine - 0.5f) * 5.2f / n, q = v + ((j / fine + 0.5f) / fine - 0.5f) * 5.2f / n;
                        float a = p * p + q * q - 1f;
                        if (a * a * a - p * p * q * q * q <= 0f) inside++;
                    }
                    float edge = inside / (float)(fine * fine);
                    var c = Color.Lerp(new Color(0.9f, 0.18f, 0.45f), new Color(1f, 0.55f, 0.75f), Mathf.Clamp01(v * 0.6f + 0.5f));
                    // A small shine at the top left.
                    float shine = Mathf.Clamp01(1f - ((u + 0.45f) * (u + 0.45f) + (v - 0.45f) * (v - 0.45f)) / 0.04f);
                    c = Color.Lerp(c, Color.white, shine * 0.7f);
                    c.a = edge;
                    px[y * n + x] = c;
                }
            t.SetPixels(px);
            t.Apply();
            return heartTexture = t;
        }
    }
}

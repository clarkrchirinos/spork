using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.Gameplay
{
    /// Now and then a small chunk of the asteroid that brought life here drifts through the pool, turning slowly in a warm
    /// glow. Touch it and it crumbles away, leaving a part the player hasn't found yet. (None come once every part is found.)
    public class AsteroidChunks : MonoBehaviour
    {
        /// The chance of one being in a new pool, and of one drifting in at each try after that; and how far apart the tries are.
        public const float FirstChance = 0.6f, LaterChance = 0.4f, TryGap = 35f;
        public const float Size = 5.6f, DriftSpeed = 0.7f, CrumbleTime = 1.1f;
        /// Past this far from the player it is gone.
        public const float LoseAt = 110f;
        static readonly Color Ember = new Color(1f, 0.5f, 0.16f, 0.28f), Dust = new Color(0.62f, 0.42f, 0.5f, 0.6f);

        public Transform chunk;
        public float Radius => Size * 0.27f;
        Transform card, glow;
        /// Where the middle of the rock is in its picture (the drawing isn't centred).
        Vector2 middle;
        Renderer glowR;
        Vector3 drift;
        float roll, spin, age, nextTry = TryGap;

        class Crumb { public Transform t; public Renderer dust; public Vector3 v; public float size, spin, roll, age; }
        readonly List<Crumb> crumbs = new List<Crumb>();
        public int Crumbs => crumbs.Count;

        CellStageGame game;
        Material[] rocks;

        public void Init(CellStageGame g)
        {
            game = g;
            var from = g.pieceMaterials ?? new Material[0];
            rocks = new Material[from.Length];
            for (int i = 0; i < from.Length; i++)
            {
                if (from[i] == null) continue;
                // Lit from above, softly, as things are in the water.
                rocks[i] = new Material(from[i]) { name = "Asteroid chunk " + i };
                rocks[i].SetVector("_Light", new Vector4(-0.55f, 0.7f, 0.5f, 0f));
                rocks[i].SetColor("_Sun", new Color(1.15f, 1.2f, 1.2f));
                rocks[i].SetColor("_Sky", new Color(0.24f, 0.26f, 0.36f));
            }
            NewPool();
        }

        void OnDestroy()
        {
            if (rocks != null) foreach (var m in rocks) if (m != null) CellAssets.Kill(m);
        }

        /// The parts one could leave: not found yet, and not already lying about.
        List<string> Left()
        {
            var left = new List<string>();
            foreach (var id in PartDrops.Droppable)
                if (!game.IsUnlocked(id) && (game.drops == null || !game.drops.items.Exists(d => d.partId == id))) left.Add(id);
            return left;
        }

        /// A new pool: the old chunk is gone, and there may be another one about.
        public void NewPool()
        {
            Clear();
            nextTry = TryGap;
            if (Random.value < FirstChance) DriftIn();
        }

        public void Clear()
        {
            if (chunk != null) CellAssets.Kill(chunk.gameObject);
            chunk = null;
            foreach (var c in crumbs) if (c.t != null) CellAssets.Kill(c.t.gameObject);
            crumbs.Clear();
        }

        /// One drifts in just out of the player's sight. False if there's nothing left for it to give.
        public bool DriftIn()
        {
            if (chunk != null || Left().Count == 0) return false;
            var at = game.player != null ? game.player.transform.position : Vector3.zero;
            float from = (game.cam != null ? game.cam.ViewReach : 25f) + Size;
            for (int tries = 0; tries < 30; tries++)
            {
                float a = Random.value * Mathf.PI * 2f;
                var p = at + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * Random.Range(from, from + 22f);
                if (p.magnitude > PlayerCell.ArenaRadius - 10f) continue;
                Make(p);
                // Across the player's way, more or less toward them.
                drift = Quaternion.Euler(0f, Random.Range(-40f, 40f), 0f) * (at - p).normalized * DriftSpeed;
                return true;
            }
            return false;
        }

        public Transform Make(Vector3 at)
        {
            if (chunk != null) CellAssets.Kill(chunk.gameObject);
            chunk = new GameObject("Asteroid chunk").transform;
            chunk.SetParent(transform, false);
            at.y = 0.3f;
            chunk.position = at;
            glow = Blob(chunk, "glow", Ember, out glowR);
            int which = rocks.Length > 0 ? Random.Range(0, rocks.Length) : -1;
            middle = game.pieceCentres != null && which >= 0 && which < game.pieceCentres.Length ? game.pieceCentres[which] : Vector2.zero;
            card = FoodSpawner.Card(chunk, which >= 0 && rocks[which] != null ? rocks[which] : game.stoneMaterial, Size, 0f);
            drift = Vector3.zero;
            roll = Random.Range(0f, 360f);
            spin = Random.Range(8f, 16f) * (Random.value < 0.5f ? -1f : 1f);
            age = 0f;
            Show();
            return chunk;
        }

        Material Rock()
        {
            var m = rocks.Length > 0 ? rocks[Random.Range(0, rocks.Length)] : null;
            return m != null ? m : game.stoneMaterial;
        }

        Transform Blob(Transform parent, string name, Color c, out Renderer r)
        {
            var t = FoodSpawner.Card(parent, game.blobMaterial, 1f, Random.value * 20f);
            t.name = name;
            r = t.GetComponent<Renderer>();
            var mpb = new MaterialPropertyBlock();
            mpb.SetFloat("_Softness", 1f);
            mpb.SetFloat("_Wobble", 0.15f);
            r.SetPropertyBlock(mpb);
            CellAssets.Tint(r, c);
            return t;
        }

        Quaternion Facing => game.cam != null && game.cam.Cam != null ? game.cam.Cam.transform.rotation : Quaternion.Euler(90f, 0f, 0f);

        void Show()
        {
            card.rotation = Facing * Quaternion.Euler(0f, 0f, roll);
            // It turns about its own middle.
            card.position = chunk.position + Vector3.up * 0.1f - card.rotation * new Vector3(middle.x, middle.y, 0f) * Size;
            glow.rotation = Facing;
            glow.localScale = Vector3.one * Size * (1.15f + 0.06f * Mathf.Sin(age * 2f));
        }

        void Update()
        {
            if (game == null || game.mode != CellStageGame.Mode.Swimming) return;
            Step(Time.deltaTime);
        }

        /// Drifts the chunk along, crumbles it when the player touches it, and moves the crumbs.
        public void Step(float dt)
        {
            StepCrumbs(dt);
            if (chunk == null)
            {
                nextTry -= dt;
                if (nextTry > 0f) return;
                nextTry = TryGap;
                if (Random.value < LaterChance) DriftIn();
                return;
            }
            age += dt;
            roll += spin * dt;
            var p = chunk.position + drift * dt;
            if (new Vector2(p.x, p.z).magnitude > PlayerCell.ArenaRadius - 4f) drift = -drift;
            else chunk.position = p;
            Show();
            if (game.player == null) return;
            var gap = chunk.position - game.player.transform.position;
            gap.y = 0f;
            if (gap.magnitude > LoseAt) { CellAssets.Kill(chunk.gameObject); chunk = null; return; }
            if (gap.magnitude < Radius + game.player.body.Radius * game.player.transform.localScale.x * 0.8f) Crumble();
        }

        /// It falls apart into crumbs and dust, and leaves a part.
        public void Crumble()
        {
            if (chunk == null) return;
            var at = chunk.position;
            CellAssets.Kill(chunk.gameObject);
            chunk = null;
            nextTry = TryGap;
            for (int i = 0; i < 20; i++)
            {
                bool dust = i >= 14;
                float a = i * 2.4f;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var c = new Crumb { size = dust ? Random.Range(1.8f, 3f) : Random.Range(0.45f, 1.25f), v = dir * Random.Range(1.2f, dust ? 2.4f : 4.8f), spin = Random.Range(-220f, 220f), roll = Random.value * 360f };
                c.t = dust ? Blob(transform, "dust", Dust, out c.dust) : FoodSpawner.Card(transform, Rock(), c.size, 0f);
                c.t.position = at + dir * Random.Range(0.1f, Radius * 0.8f) + Vector3.up * (dust ? 0f : 0.2f);
                crumbs.Add(c);
            }
            StepCrumbs(0f);
            game.sounds?.Pop(at);
            var left = Left();
            if (left.Count == 0 || game.drops == null) return;
            var id = left[Random.Range(0, left.Count)];
            game.drops.Make(id, at);
            if (game.hud != null) game.hud.Toast("The piece of asteroid crumbled, and there's something inside!");
        }

        void StepCrumbs(float dt)
        {
            for (int i = crumbs.Count - 1; i >= 0; i--)
            {
                var c = crumbs[i];
                c.age += dt;
                float k = c.age / CrumbleTime;
                if (k >= 1f || c.t == null)
                {
                    if (c.t != null) CellAssets.Kill(c.t.gameObject);
                    crumbs.RemoveAt(i);
                    continue;
                }
                c.v *= Mathf.Exp(-2.4f * dt);
                c.t.position += c.v * dt;
                c.roll += c.spin * dt;
                c.t.rotation = Facing * Quaternion.Euler(0f, 0f, c.roll);
                // Bits shrink to nothing; dust spreads and fades.
                c.t.localScale = Vector3.one * c.size * (c.dust != null ? 0.7f + k : 1f - k * k);
                if (c.dust != null) CellAssets.Tint(c.dust, new Color(Dust.r, Dust.g, Dust.b, Dust.a * (1f - k)));
            }
        }
    }
}

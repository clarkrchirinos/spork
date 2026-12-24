using System.Collections.Generic;
using UnityEngine;

namespace Spork.Gameplay
{
    public enum FoodKind { Plant, Meat }

    /// One piece of food: the designer's drawing on a card that always faces the camera.
    public class FoodItem : MonoBehaviour
    {
        public FoodKind kind;
        public float size = 1.5f;
        public bool eaten;
        public float respawnAt;
        /// Meat left by a dead creature. It doesn't come back once eaten, and rots away if nobody eats it.
        public bool dropped;
        public float rotAt;
        /// Sideways speed from being bumped. Water slows it down.
        public Vector3 drift;

        /// How far the food's body reaches from its centre, for bumping.
        public float Radius => size * 0.3f;

        Transform card;
        Transform eater;
        float eatTime, phase;

        public void Init(FoodKind k, float s, Transform cardTransform)
        {
            kind = k;
            size = s;
            card = cardTransform;
            phase = Random.value * 10f;
        }

        public void Eat(Transform by)
        {
            eaten = true;
            eater = by;
            eatTime = 0f;
        }

        public void Respawn(Vector3 pos)
        {
            eaten = false;
            eater = null;
            drift = Vector3.zero;
            transform.position = pos;
            transform.localScale = Vector3.one;
            gameObject.SetActive(true);
        }

        public void Face(Camera cam)
        {
            if (card == null || cam == null) return;
            // Seaweed is turned 45 degrees to the right (clockwise on screen); meat rocks gently.
            float roll = kind == FoodKind.Meat ? Mathf.Sin(Time.time * 1.3f + phase) * 8f : -45f;
            card.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, roll);
        }

        void Update() => Step(Time.deltaTime);

        /// One frame of drifting (and being eaten), dt seconds long.
        public void Step(float dt)
        {
            if (eaten)
            {
                eatTime += dt;
                float k = Mathf.Clamp01(eatTime / 0.25f);
                transform.localScale = Vector3.one * (1f - k);
                if (eater != null) transform.position = Vector3.Lerp(transform.position, eater.position, k * 0.5f);
                if (k >= 1f)
                {
                    respawnAt = Time.time + Random.Range(5f, 9f);
                    gameObject.SetActive(false);
                }
                return;
            }
            var game = CellStageGame.Instance;
            var flow = game != null && game.currents != null && game.mode == CellStageGame.Mode.Swimming ? game.currents.Flow(transform.position) : Vector3.zero;
            var p = transform.position + (drift + flow) * dt;
            // Currents can carry food a long way, but never out of the pool.
            if (p.magnitude > PlayerCell.ArenaRadius) p = p.normalized * PlayerCell.ArenaRadius;
            drift *= Mathf.Exp(-2.5f * dt);
            p.y = Mathf.Sin(Time.time * 0.8f + phase) * 0.08f;
            transform.position = p;
        }

        void LateUpdate() => Face(Camera.main);
    }

    /// Scatters seaweed and meat around the pool and puts eaten food back after a while.
    public class FoodSpawner : MonoBehaviour
    {
        public float radius = PlayerCell.ArenaRadius - 8f;
        public readonly List<FoodItem> items = new List<FoodItem>();
        readonly PoolGrid<FoodItem> grid = new PoolGrid<FoodItem>();
        float biggest;

        /// The food that may touch something this far out from a spot (some of it is a bit farther).
        public List<FoodItem> Near(Vector3 at, float reach, List<FoodItem> into)
        {
            if (grid.Fill(items))
            {
                biggest = 0f;
                foreach (var f in items) biggest = Mathf.Max(biggest, f.Radius);
            }
            grid.Near(at, reach + biggest, into);
            return into;
        }

        /// Seaweed grows mostly in patches; the rest are stragglers anywhere in the pool.
        public int patchCount = 52;
        public float patchRadius = 5f, stragglerShare = 0.2f;
        public readonly List<Vector3> patches = new List<Vector3>();

        Material plantMat, meatMat;
        Transform avoid;
        static Mesh quad;

        public static Mesh Quad
        {
            get
            {
                if (quad != null) return quad;
                quad = new Mesh { name = "card" };
                quad.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) });
                quad.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
                quad.SetTriangles(new[] { 0, 2, 1, 2, 3, 1 }, 0);
                quad.RecalculateNormals();
                quad.RecalculateBounds();
                return quad;
            }
        }

        public void Init(Material plant, Material meat, Transform player, int plants = 260, int meats = 36)
        {
            plantMat = plant;
            meatMat = meat;
            avoid = player;
            PlacePatches();
            for (int i = 0; i < plants; i++) Make(FoodKind.Plant);
            for (int i = 0; i < meats; i++) Make(FoodKind.Meat);
        }

        public static Transform Card(Transform parent, Material mat, float size, float phase)
        {
            var go = new GameObject("card");
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = Quad;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var mpb = new MaterialPropertyBlock();
            mpb.SetFloat("_Phase", phase);
            r.SetPropertyBlock(mpb);
            return go.transform;
        }

        /// Puts a piece of meat from a dead creature at a spot (reusing an old piece if one is free).
        public FoodItem Drop(Vector3 at)
        {
            var f = items.Find(x => x.dropped && !x.gameObject.activeSelf);
            if (f == null)
            {
                f = Make(FoodKind.Meat);
                f.dropped = true;
            }
            f.Respawn(at);
            f.rotAt = Time.time + 60f;
            return f;
        }

        FoodItem Make(FoodKind kind)
        {
            var go = new GameObject(kind == FoodKind.Plant ? "Seaweed" : "Meat");
            go.transform.SetParent(transform, false);
            float size = kind == FoodKind.Plant ? Random.Range(2.3f, 2.9f) : Random.Range(2.1f, 2.5f);
            var card = Card(go.transform, kind == FoodKind.Plant ? plantMat : meatMat, size, Random.value * 20f);
            var f = go.AddComponent<FoodItem>();
            f.Init(kind, size, card);
            go.transform.position = Spot(kind);
            items.Add(f);
            return f;
        }

        /// New patch centres, spread apart from each other.
        void PlacePatches()
        {
            patches.Clear();
            for (int tries = 0; patches.Count < patchCount && tries < 400; tries++)
            {
                var c = Random.insideUnitCircle * (radius - patchRadius);
                var p = new Vector3(c.x, 0f, c.y);
                if (patches.Exists(q => (q - p).magnitude < patchRadius * 3f)) continue;
                patches.Add(p);
            }
        }

        /// Where a piece of food goes: seaweed mostly in a patch, sometimes a straggler; meat anywhere.
        Vector3 Spot(FoodKind kind)
        {
            if (kind != FoodKind.Plant || patches.Count == 0 || Random.value < stragglerShare) return RandomSpot();
            for (int tries = 0; tries < 20; tries++)
            {
                var c = Random.insideUnitCircle * patchRadius;
                var p = patches[Random.Range(0, patches.Count)] + new Vector3(c.x, 0f, c.y);
                if (avoid == null || (p - avoid.position).sqrMagnitude > 36f) return p;
            }
            return RandomSpot();
        }

        Vector3 RandomSpot()
        {
            for (int tries = 0; tries < 20; tries++)
            {
                var c = Random.insideUnitCircle * radius;
                var p = new Vector3(c.x, 0f, c.y);
                if (avoid == null || (p - avoid.position).sqrMagnitude > 36f) return p;
            }
            return new Vector3(radius * 0.7f, 0f, 0f);
        }

        /// Moves every piece of food to a new random spot (used after swimming up into a new zone).
        public void ScatterAll()
        {
            grid.Forget();
            PlacePatches();
            foreach (var f in items)
            {
                if (f.dropped) f.gameObject.SetActive(false);
                else f.Respawn(Spot(f.kind));
            }
        }

        public void FaceAll(Camera cam)
        {
            foreach (var f in items) f.Face(cam);
        }

        void Update()
        {
            foreach (var f in items)
            {
                if (f.dropped)
                {
                    if (f.gameObject.activeSelf && !f.eaten && Time.time >= f.rotAt) f.gameObject.SetActive(false);
                    continue;
                }
                if (f.eaten && !f.gameObject.activeSelf && Time.time >= f.respawnAt) f.Respawn(Spot(f.kind));
            }
        }
    }
}

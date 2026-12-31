using Spork.Cell;
using System.Collections.Generic;
using UnityEngine;

namespace Spork.Gameplay
{
    /// Water currents: long strips of the pool where the water flows one way. Streams of tiny bubbles show where
    /// they are and which way they go, and anything inside (the player, other cells, food) gets carried along.
    /// Each level gets a new layout.
    public class CurrentField : MonoBehaviour
    {
        /// One strip of moving water.
        public class Current
        {
            public Vector3 centre, dir;
            public float length, width, strength;
            /// Past the render distance: its bubbles are hidden and stop moving.
            public bool far;
            public readonly List<(Transform t, float along, float side, float speed, float size)> bubbles =
                new List<(Transform, float, float, float, float)>();
            /// Which of them are shown (one that can't be seen isn't).
            public readonly List<bool> shown = new List<bool>();
            public Transform root;

            Vector3 Side => new Vector3(dir.z, 0f, -dir.x);

            /// How hard the water flows at a point: full in the middle, easing off to nothing at the sides and ends.
            public float Strength(Vector3 p)
            {
                var d = p - centre;
                d.y = 0f;
                if (d.sqrMagnitude > (length * length + width * width) * 0.25f) return 0f;
                float along = Vector3.Dot(d, dir) / (length * 0.5f), side = Vector3.Dot(d, Side) / (width * 0.5f);
                if (Mathf.Abs(along) >= 1f || Mathf.Abs(side) >= 1f) return 0f;
                float across = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1f, Mathf.Abs(side)));
                float ends = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 1f, Mathf.Abs(along)));
                return strength * across * ends;
            }

            public Vector3 Point(float along, float side) => centre + dir * along + Side * side;
        }

        /// How many currents each level has, their size, and how fast they flow (the player swims at about 3.4).
        public const int Count = 16;
        public const float Length = 42f, Width = 8f, Speed = 2.2f;
        /// Tiny bubbles per square unit of current, and their size range.
        const float BubbleDensity = 0.2f, MinBubble = 0.16f, MaxBubble = 0.34f;

        public readonly List<Current> currents = new List<Current>();
        CellStageGame game;
        Material bubbleMat;

        public void Init(CellStageGame g, Material bubble)
        {
            game = g;
            bubbleMat = bubble;
            Scatter();
        }

        float Scale => game != null && game.player != null ? game.player.transform.localScale.x : 1f;

        /// Lays out new currents, none of them over the player.
        public void Scatter()
        {
            foreach (var c in currents) if (c.root != null) CellAssets.Kill(c.root.gameObject);
            currents.Clear();
            var player = game != null && game.player != null ? game.player.transform.position : Vector3.zero;
            float s = Scale;
            for (int i = 0; i < Count; i++)
            {
                for (int tries = 0; tries < 60; tries++)
                {
                    var p = Random.insideUnitCircle * (PlayerCell.ArenaRadius - 18f);
                    var a = Random.Range(0f, Mathf.PI * 2f);
                    var c = new Current
                    {
                        centre = new Vector3(p.x, 0f, p.y),
                        dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)),
                        length = Length * Random.Range(0.8f, 1.15f),
                        width = Width * s * Random.Range(0.85f, 1.2f),
                        strength = Speed * s,
                    };
                    // Keep the player's spot calm, and keep currents apart from each other.
                    if (Distance(c, player) < 8f * s) continue;
                    if (currents.Exists(o => (o.centre - c.centre).magnitude < 20f)) continue;
                    Make(c);
                    break;
                }
            }
        }

        /// How far a point is from the nearest current's strip (0 inside one; very far if there are none).
        public float DistanceTo(Vector3 p)
        {
            float best = float.MaxValue;
            foreach (var c in currents) best = Mathf.Min(best, Distance(c, p));
            return best;
        }

        /// The shortest distance from a point to a current's strip (0 inside it).
        static float Distance(Current c, Vector3 p)
        {
            var d = p - c.centre;
            d.y = 0f;
            var side = new Vector3(c.dir.z, 0f, -c.dir.x);
            float along = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(d, c.dir)) - c.length * 0.5f);
            float across = Mathf.Max(0f, Mathf.Abs(Vector3.Dot(d, side)) - c.width * 0.5f);
            return new Vector2(along, across).magnitude;
        }

        public Current Make(Current c)
        {
            c.root = new GameObject("Current").transform;
            c.root.SetParent(transform, false);
            currents.Add(c);
            if (bubbleMat == null) return c;
            int n = Mathf.RoundToInt(c.length * c.width * BubbleDensity / Scale);
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("tiny bubble");
                go.transform.SetParent(c.root, false);
                float size = Random.Range(MinBubble, MaxBubble) * Scale;
                FoodSpawner.Card(go.transform, bubbleMat, 1f, Random.value * 20f);
                // Bubbles bunch towards the middle of the stream, where the water is fastest.
                float side = (Random.value + Random.value - 1f) * c.width * 0.45f;
                c.shown.Add(true);
                c.bubbles.Add((go.transform, Random.Range(-0.5f, 0.5f) * c.length, side, Random.Range(1.1f, 1.7f), size));
            }
            Step(c, 0f);
            return c;
        }

        /// How the water moves at a point: the flow of every current it is in, added up. Zero outside them.
        public Vector3 Flow(Vector3 p)
        {
            var v = Vector3.zero;
            foreach (var c in currents) v += c.dir * c.Strength(p);
            return v;
        }

        void Update()
        {
            bool swimming = game != null && game.mode == CellStageGame.Mode.Swimming;
            float dt = swimming ? Time.deltaTime : 0f;
            // The rushing water gets louder the closer the player is to a current (and goes quiet in the editor).
            if (game != null && game.sounds != null && game.player != null)
                game.sounds.NearCurrent(swimming ? DistanceTo(game.player.transform.position) : float.MaxValue);
            var me = game != null && game.player != null ? game.player.transform.position : Vector3.zero;
            foreach (var c in currents)
            {
                var d = c.centre - me;
                d.y = 0f;
                bool far = game != null && game.player != null && d.magnitude > RenderDistance.Distance + c.length * 0.5f;
                if (far != c.far)
                {
                    c.far = far;
                    for (int i = 0; i < c.bubbles.Count; i++) if (c.bubbles[i].t != null) { c.bubbles[i].t.gameObject.SetActive(!far); c.shown[i] = !far; }
                }
                if (!far) Step(c, dt);
            }
        }

        /// Moves a current's bubbles on downstream, starting them again at the top when they reach the end.
        public void Step(Current c, float dt)
        {
            var cam = Camera.main;
            var turned = cam != null ? cam.transform.rotation : Quaternion.identity;
            var sight = game != null ? game.renderDistance : null;
            float half = c.length * 0.5f, grown = Scale;
            for (int i = 0; i < c.bubbles.Count; i++)
            {
                var (t, along, side, speed, size) = c.bubbles[i];
                if (t == null) continue;
                along += c.strength * speed * dt;
                if (along > half) along -= c.length;
                c.bubbles[i] = (t, along, side, speed, size);
                // A little sideways wobble, and they swell in at the start and shrink away at the end.
                float wob = Mathf.Sin(along * 0.9f + i) * 0.25f * grown;
                var at = c.Point(along, side + wob) + Vector3.up * 0.15f;
                bool seen = sight == null || sight.Seen(at, 1f);
                if (seen != c.shown[i]) { c.shown[i] = seen; t.gameObject.SetActive(seen); }
                if (!seen) continue;
                float edge = Mathf.Clamp01((half - Mathf.Abs(along)) / (c.length * 0.12f));
                if (cam != null) t.SetPositionAndRotation(at, turned);
                else t.position = at;
                t.localScale = Vector3.one * size * edge;
            }
        }
    }
}

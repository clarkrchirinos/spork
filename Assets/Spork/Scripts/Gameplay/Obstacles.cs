using System.Collections.Generic;
using Spork.Cell;
using UnityEngine;

namespace Spork.Gameplay
{
    public enum ObstacleKind { Bubble, Snowflake, Stone, Shell }

    /// One obstacle: a designer drawing on a card that faces the camera.
    /// Bubbles are solid and round, and a spike pops them. Snowflakes sway, and cells can push through them, slowly.
    /// Stones and shells are solid, lie at a random turn, and can be shoved along: stones are heavy, shells much heavier.
    public class Obstacle : MonoBehaviour
    {
        public ObstacleKind kind;
        public float radius, size;
        public bool popped;
        Transform card;
        float phase, popTime;
        /// How far the drawing is turned (degrees), and how fast a shoved stone or shell is still sliding.
        public float roll;
        public Vector3 drift;

        /// Solid obstacles keep cells and food out (snowflakes can be swum through).
        public bool Solid => kind != ObstacleKind.Snowflake;
        /// Stones and shells can be shoved; bubbles can't.
        public bool Movable => kind == ObstacleKind.Stone || kind == ObstacleKind.Shell;
        /// How heavy it is: grows with its area, and a shell is far heavier than a stone of the same size.
        public float Mass => (kind == ObstacleKind.Shell ? ObstacleField.ShellWeight : ObstacleField.StoneWeight) * radius * radius;

        public void Init(ObstacleKind k, float s, Transform cardTransform)
        {
            kind = k;
            size = s;
            card = cardTransform;
            phase = Random.value * 10f;
            // The drawings fill about half their square; this is the part that counts.
            radius = s * (k switch
            {
                ObstacleKind.Bubble => 0.25f,
                ObstacleKind.Stone => 0.31f,
                ObstacleKind.Shell => 0.26f,
                _ => 0.27f,
            });
            if (Movable)
            {
                // Lies at a random turn. The light is turned back the other way, so it still comes from the top left.
                roll = Random.Range(0f, 360f);
                var r = card != null ? card.GetComponent<Renderer>() : null;
                if (r != null)
                {
                    var mpb = new MaterialPropertyBlock();
                    r.GetPropertyBlock(mpb);
                    var back = Quaternion.Euler(0f, 0f, -roll);
                    var light = back * new Vector3(-0.55f, 0.7f, 0f);
                    var shadow = back * new Vector3(0.018f, -0.026f, 0f);
                    mpb.SetVector("_LightDir", new Vector4(light.x, light.y, 0f, 0f));
                    mpb.SetVector("_ShadowOffset", new Vector4(shadow.x, shadow.y, 0f, 0f));
                    r.SetPropertyBlock(mpb);
                }
            }
        }

        /// How much a touched bubble wobbles, and how long ago it was touched.
        public const float JiggleSize = 0.2f, JiggleTime = 1.1f;
        float jiggle, jiggleAge = 99f;
        Vector3 jiggleFrom;
        public Vector3 Shown => card.localScale;
        public bool Jiggling => jiggleAge < JiggleTime;

        /// Something bumped into the bubble from a side (dir: the way it was pushed), softly (0) to hard (1).
        public void Jiggle(Vector3 dir, float hard)
        {
            jiggle = JiggleSize * Mathf.Lerp(0.45f, 1f, Mathf.Clamp01(hard));
            jiggleFrom = dir;
            jiggleAge = 0f;
        }

        /// One frame of the wobble: squashed the way it was hit, then springing back and forth until it settles.
        public void StepJiggle(float dt, Transform view)
        {
            if (!Jiggling || card == null) return;
            jiggleAge += dt;
            if (!Jiggling) { card.localScale = Vector3.one * size; return; }
            float x = Vector3.Dot(jiggleFrom, view.right), y = Vector3.Dot(jiggleFrom, view.up);
            float along = Mathf.Abs(x) >= Mathf.Abs(y) ? 1f : -1f;
            float k = jiggle * (1f - jiggleAge / JiggleTime) * Mathf.Exp(-jiggleAge * 2f) * Mathf.Cos(jiggleAge * 21f) * along;
            card.localScale = new Vector3(1f - k, 1f + k, 1f) * size;
        }

        public void Pop()
        {
            if (popped) return;
            popped = true;
            popTime = 0f;
        }

        void Update()
        {
            if (!popped) return;
            // A quick swell, then gone.
            popTime += Time.deltaTime;
            float k = popTime / 0.15f;
            if (card != null) card.localScale = Vector3.one * size * (1f + k * 0.3f);
            if (k >= 1f) gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (card == null || cam == null || popped) return;
            StepJiggle(Time.deltaTime, cam.transform);
            float t = Time.time + phase;
            // Bubbles stay round (but wobble when touched); snowflakes rock gently (the drawing itself sways in the shader).
            float sway = kind == ObstacleKind.Snowflake ? Mathf.Sin(t * 0.6f) * 10f : 0f;
            card.rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, roll + sway);
            var p = transform.position;
            p.y = Mathf.Sin(t * 0.5f) * 0.12f;
            transform.position = p;
        }
    }

    /// A little bubble flung out when a big one pops. It drifts outward, slows, then pops itself a moment later.
    public class BubbleBit : MonoBehaviour
    {
        Transform card;
        Vector3 drift;
        float size, life, age;
        bool popping;
        float popAge;

        public void Init(Transform cardTransform, float s, Vector3 velocity, float lifetime)
        {
            card = cardTransform;
            size = s;
            drift = velocity;
            life = lifetime;
        }

        void Update() => Step(Time.deltaTime);

        /// Moves the bubble on by dt seconds. False once it has popped and gone.
        public bool Step(float dt)
        {
            if (!gameObject.activeSelf) return false;
            var cam = Camera.main;
            if (card != null && cam != null) card.rotation = cam.transform.rotation;
            if (!popping)
            {
                age += dt;
                transform.position += drift * dt;
                drift *= Mathf.Exp(-3f * dt);
                // A gentle wobble so they look like bubbles, not dots.
                float w = 1f + Mathf.Sin(age * 18f + size * 7f) * 0.06f;
                if (card != null) card.localScale = new Vector3(size * w, size / w, size);
                if (age >= life)
                {
                    popping = true;
                    CellStageGame.Instance?.sounds?.PopSmall(transform.position);
                }
                return true;
            }
            // Its own little pop: a quick swell, then gone.
            popAge += dt;
            if (card != null) card.localScale = Vector3.one * size * (1f + popAge / 0.08f * 0.4f);
            if (popAge < 0.08f) return true;
            gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(gameObject);
            return false;
        }
    }

    /// Scatters bubbles and snowflakes around the pool (a new layout in each level), keeps cells and food out of
    /// bubbles, slows anything inside a snowflake, and pops bubbles that spikes touch. Popped bubbles come back later.
    public class ObstacleField : MonoBehaviour
    {
        public int bubbles = 44, snowflakes = 32, stones = 40, shells = 12;
        /// How heavy stones and shells are for their size (a cell weighs about 1 for its size). Shoved obstacles slow down this fast in the water.
        public const float StoneWeight = 0.75f, ShellWeight = 10f, SlideDrag = 3f;
        /// How hard a current pushes a stone (it ends up drifting at about CurrentPush / SlideDrag of the water's speed).
        public const float CurrentPush = 1.8f;
        /// A bubble bounces whatever swims into it: this share of its speed back, and at least this fast.
        public const float BubbleBounce = 0.45f, BubbleBounceLeast = 2.2f;
        /// How quickly a snowflake soaks up speed (per second). Higher is thicker.
        public const float SnowDrag = 3.5f;

        public readonly List<Obstacle> obstacles = new List<Obstacle>();
        readonly PoolGrid<Obstacle> grid = new PoolGrid<Obstacle>();
        /// What was found last (only for a moment).
        readonly List<Obstacle> close = new List<Obstacle>(), beside = new List<Obstacle>();
        float biggest;

        /// The obstacles that may touch something this far out from a spot (some of them are a bit farther).
        List<Obstacle> Near(Vector3 at, float reach, List<Obstacle> into)
        {
            if (grid.Fill(obstacles))
            {
                biggest = 0f;
                foreach (var o in obstacles) biggest = Mathf.Max(biggest, o.radius);
            }
            grid.Near(at, reach + biggest, into);
            return into;
        }
        readonly List<float> refillAt = new List<float>();
        Material bubbleMat, snowMat, stoneMat, shellMat;
        CellStageGame game;

        /// Small bubbles get their own bright look (white rim, pale middle, shine) so they show up against the water.
        Material bitMat;
        /// The see-through tiny-bubble material (also used for the bubbles in currents).
        public Material BitMaterial => bitMat != null ? bitMat : bubbleMat;

        public void Init(CellStageGame g, Material bubble, Material snow, Material stone = null, Material shell = null)
        {
            game = g;
            bubbleMat = bubble;
            snowMat = snow;
            stoneMat = stone;
            shellMat = shell;
            if (bubble != null)
            {
                bitMat = new Material(bubble) { name = "Bubble bit" };
                bitMat.SetTexture("_BaseMap", BitTexture());
                bitMat.SetFloat("_ShadeStrength", 0.3f);
                bitMat.SetFloat("_Glass", 0f);
                bitMat.SetFloat("_Highlight", 0f);
                bitMat.SetFloat("_RimDark", 0f);
                bitMat.SetColor("_ShadowColor", Color.clear);
            }
            Scatter();
        }

        static float SizeFor(ObstacleKind k) => k switch
        {
            ObstacleKind.Bubble => Random.Range(2.5f, 11f),
            ObstacleKind.Stone => Random.Range(3.5f, 10f),
            ObstacleKind.Shell => Random.Range(4f, 11f),
            _ => Random.Range(5f, 8.5f),
        };

        /// The drawing for each kind of obstacle.
        Material MatFor(ObstacleKind k) => k switch
        {
            ObstacleKind.Bubble => bubbleMat,
            ObstacleKind.Stone => stoneMat,
            ObstacleKind.Shell => shellMat,
            _ => snowMat,
        };

        /// Throws the obstacles somewhere new, away from the player and from each other.
        public void Scatter()
        {
            grid.Forget();
            foreach (var o in obstacles) if (o != null) CellAssets.Kill(o.gameObject);
            obstacles.Clear();
            foreach (var b in bits) if (b != null) CellAssets.Kill(b.gameObject);
            bits.Clear();
            refillAt.Clear();
            for (int i = 0; i < bubbles; i++) Place(ObstacleKind.Bubble);
            for (int i = 0; i < snowflakes; i++) Place(ObstacleKind.Snowflake);
            for (int i = 0; i < stones; i++) Place(ObstacleKind.Stone);
            for (int i = 0; i < shells; i++) Place(ObstacleKind.Shell);
        }

        Obstacle Place(ObstacleKind kind)
        {
            if (MatFor(kind) == null) return null;
            var player = game.player != null ? game.player.transform.position : Vector3.zero;
            float size = SizeFor(kind), r = size * 0.27f;
            for (int tries = 0; tries < 40; tries++)
            {
                var c = Random.insideUnitCircle * (PlayerCell.ArenaRadius - 6f);
                var p = new Vector3(c.x, 0f, c.y);
                if ((p - player).magnitude < r + 9f) continue;
                if (obstacles.Exists(o => !o.popped && (o.transform.position - p).magnitude < o.radius + r + 5f)) continue;
                return Make(kind, size, p);
            }
            return null;
        }

        public Obstacle Make(ObstacleKind kind, float size, Vector3 at)
        {
            var go = new GameObject(kind.ToString());
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            var card = FoodSpawner.Card(go.transform, MatFor(kind), size, Random.value * 20f);
            var o = go.AddComponent<Obstacle>();
            o.Init(kind, size, card);
            obstacles.Add(o);
            return o;
        }

        /// Moves an obstacle somewhere else in the pool, away from the given spot (used to clear the middle when the player hatches).
        public void Relocate(Obstacle o, Vector3 awayFrom, float clear)
        {
            for (int tries = 0; tries < 60; tries++)
            {
                var c = Random.insideUnitCircle * (PlayerCell.ArenaRadius - 6f);
                var p = new Vector3(c.x, 0f, c.y);
                if ((p - awayFrom).magnitude < clear + o.radius) continue;
                if (obstacles.Exists(x => x != o && !x.popped && (x.transform.position - p).magnitude < x.radius + o.radius + 3f)) continue;
                o.transform.position = p;
                return;
            }
            var away = o.transform.position - awayFrom;
            away.y = 0f;
            o.transform.position = awayFrom + (away.sqrMagnitude > 1e-4f ? away.normalized : Vector3.forward) * (clear + o.radius + 1f);
        }

        /// Bends a swimming direction around any bubble just ahead (snowflakes are avoided too, to skip the slog).
        public Vector3 Steer(Vector3 from, Vector3 dir, float bodyRadius)
        {
            if (dir.sqrMagnitude < 1e-6f) return dir;
            var steer = dir;
            foreach (var o in Near(from, bodyRadius + 3f, close))
            {
                if (o.popped) continue;
                var to = o.transform.position - from;
                to.y = 0f;
                float d = to.magnitude, clear = o.radius + bodyRadius + 3f;
                if (d > clear || Vector3.Dot(dir, to) <= 0f) continue;
                var side = Vector3.Cross(Vector3.up, to).normalized;
                if (Vector3.Dot(side, dir) < 0f) side = -side;
                steer += side * (1f - d / clear) * 2.5f;
            }
            steer.y = 0f;
            return steer.normalized;
        }

        /// Pushes a round body out of every solid obstacle (bubbles, stones, shells). Returns the outward direction if it was touching one.
        public bool PushOut(Transform t, float bodyRadius, out Vector3 normal)
        {
            normal = Vector3.zero;
            bool hit = false;
            foreach (var o in Near(t.position, bodyRadius, close))
            {
                if (o.popped || !o.Solid) continue;
                var d = t.position - o.transform.position;
                d.y = 0f;
                float gap = d.magnitude, need = o.radius + bodyRadius;
                if (gap >= need) continue;
                var n = gap > 1e-4f ? d / gap : Vector3.forward;
                var p = t.position + n * (need - gap);
                p.y = t.position.y;
                t.position = p;
                normal += n;
                hit = true;
            }
            if (hit) normal.Normalize();
            return hit;
        }

        /// Keeps a swimming cell out of every solid obstacle, and lets it shove stones and shells. The cell and the obstacle
        /// end up moving together along the push, sharing the cell's speed by weight, so a light stone gets a good share and
        /// a heavy shell hardly any. True if it touched anything; fixedHit if one of those was a bubble (which doesn't move).
        public bool Collide(Transform t, float bodyRadius, ref Vector3 velocity, out Vector3 normal, out bool fixedHit)
        {
            normal = Vector3.zero;
            fixedHit = false;
            bool hit = false;
            float cellMass = bodyRadius * bodyRadius;
            foreach (var o in Near(t.position, bodyRadius, close))
            {
                if (o.popped || !o.Solid) continue;
                var d = t.position - o.transform.position;
                d.y = 0f;
                float gap = d.magnitude, need = o.radius + bodyRadius;
                if (gap >= need) continue;
                var n = gap > 1e-4f ? d / gap : Vector3.forward;
                var p = t.position + n * (need - gap);
                p.y = t.position.y;
                t.position = p;
                normal += n;
                hit = true;
                float into = Vector3.Dot(velocity, -n);
                if (!o.Movable)
                {
                    fixedHit = true;
                    if (into <= 0f) continue;
                    velocity += n * into;
                    if (o.kind == ObstacleKind.Bubble && into > 0.2f)
                    {
                        velocity += n * Mathf.Max(into * BubbleBounce, BubbleBounceLeast);
                        o.Jiggle(-n, into / 8f);
                    }
                    continue;
                }
                // Already sliding away faster than the cell is coming? Then nothing to share.
                float ahead = Vector3.Dot(o.drift, -n);
                if (into <= ahead) continue;
                float m = o.Mass, shared = (cellMass * into + m * ahead) / (cellMass + m);
                velocity += n * (into - shared);
                o.drift += -n * (shared - ahead);
            }
            if (hit) normal.Normalize();
            return hit;
        }

        /// Moves shoved stones and shells along, slowing them in the water, and keeps them out of each other, out of
        /// bubbles and inside the pool.
        public void Slide(float dt)
        {
            var currents = game != null ? game.currents : null;
            foreach (var o in obstacles)
            {
                // Stones in a current get carried along by it (slower than the water; shells are too heavy).
                if (currents != null && o.kind == ObstacleKind.Stone && !o.popped)
                {
                    var flow = currents.Flow(o.transform.position);
                    if (flow.sqrMagnitude > 1e-6f) o.drift += flow * CurrentPush * dt;
                }
                if (!o.Movable || o.popped || o.drift.sqrMagnitude < 1e-6f) continue;
                o.drift.y = 0f;
                var p = o.transform.position + o.drift * dt;
                o.drift *= Mathf.Exp(-SlideDrag * dt);
                foreach (var other in Near(p, o.radius, beside))
                {
                    if (other == o || other.popped || !other.Solid) continue;
                    var d = p - other.transform.position;
                    d.y = 0f;
                    float gap = d.magnitude, need = o.radius + other.radius;
                    if (gap >= need) continue;
                    var n = gap > 1e-4f ? d / gap : Vector3.forward;
                    float into = Vector3.Dot(o.drift, -n);
                    if (other.Movable)
                    {
                        // Knocks the other one along, sharing the speed by weight, and they part.
                        float share = o.Mass / (o.Mass + other.Mass);
                        other.transform.position -= n * (need - gap) * share;
                        p += n * (need - gap) * (1f - share);
                        if (into > 0f)
                        {
                            float ahead = Vector3.Dot(other.drift, -n), shared = share * into + (1f - share) * ahead;
                            if (into > ahead)
                            {
                                o.drift += n * (into - shared);
                                other.drift += -n * (shared - ahead);
                            }
                        }
                    }
                    else
                    {
                        p += n * (need - gap);
                        if (into > 0f) o.drift += n * into;
                    }
                }
                // The wall of the pool stops it.
                float edge = PlayerCell.ArenaRadius - o.radius;
                var flat = new Vector3(p.x, 0f, p.z);
                if (flat.magnitude > edge)
                {
                    var outward = flat.normalized;
                    flat = outward * edge;
                    float outSpeed = Vector3.Dot(o.drift, outward);
                    if (outSpeed > 0f) o.drift -= outward * outSpeed;
                }
                o.transform.position = new Vector3(flat.x, o.transform.position.y, flat.z);
            }
        }

        /// True if a round body overlaps a snowflake.
        public bool InSnow(Vector3 at, float bodyRadius)
        {
            foreach (var o in Near(at, bodyRadius * 0.5f, close))
            {
                if (o.popped || o.kind != ObstacleKind.Snowflake) continue;
                var d = at - o.transform.position;
                d.y = 0f;
                if (d.magnitude < o.radius + bodyRadius * 0.5f) return true;
            }
            return false;
        }

        /// Pops every bubble a spike on this cell touches, and every bubble a snapper jaw bites into (the jaw snaps as it does).
        void PopWithSpikes(CellBody body)
        {
            if (!body.Armed) return;
            foreach (var o in Near(body.transform.position, body.ArmReach, close))
            {
                if (o.popped || o.kind != ObstacleKind.Bubble) continue;
                if (body.SpikeAt(o.transform.position, o.radius))
                {
                    Popped(o);
                    // The player's spike goes in with a jolt: the player is knocked back off it.
                    if (game.player != null && body == game.player.body) game.player.Bumped(o.transform.position);
                    continue;
                }
                foreach (var (def, tip, reach) in body.MouthTips())
                {
                    if (def.id != "jaw") continue;
                    var d = tip - o.transform.position;
                    d.y = 0f;
                    if (d.magnitude > o.radius + reach) continue;
                    body.MouthAct(def, tip);
                    Popped(o);
                    break;
                }
            }
        }

        /// The little bubbles from recent pops (for checks).
        public readonly List<BubbleBit> bits = new List<BubbleBit>();

        void Popped(Obstacle o)
        {
            o.Pop();
            game.sounds?.Pop(o.transform.position);
            Burst(o.transform.position, o.radius);
            refillAt.Add(Time.time + Random.Range(15f, 25f));
        }

        static Texture2D bitTexture;

        /// A small bright bubble: a thick white rim, a pale see-through middle and a shine spot at the top left.
        public static Texture2D BitTexture()
        {
            if (bitTexture != null) return bitTexture;
            const int n = 96;
            bitTexture = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Bubble bit", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f, r = Mathf.Sqrt(u * u + v * v);
                    float edge = Mathf.Clamp01((0.9f - r) * n * 0.5f);                  // crisp outer edge
                    float rim = Mathf.Clamp01(1f - Mathf.Abs(r - 0.78f) / 0.12f);          // bright ring just inside the edge
                    float shine = Mathf.Clamp01(1f - new Vector2(u + 0.3f, v - 0.34f).magnitude / 0.17f);
                    float glint = Mathf.Clamp01(1f - new Vector2(u - 0.35f, v + 0.3f).magnitude / 0.08f) * 0.8f;
                    float lit = Mathf.Max(rim, Mathf.Max(shine, glint));
                    var c = Color.Lerp(new Color(0.6f, 0.92f, 1f), Color.white, lit);
                    c.a = edge * Mathf.Max(0.1f, lit);                                     // see-through middle
                    px[y * n + x] = c;
                }
            bitTexture.SetPixels(px);
            bitTexture.Apply(true);
            return bitTexture;
        }

        /// Throws a ring of small bubbles out from where a big one popped; each pops on its own shortly after.
        void Burst(Vector3 at, float radius)
        {
            bits.RemoveAll(b => b == null || !b.gameObject.activeSelf);
            int n = Mathf.Clamp(Mathf.RoundToInt(5f + radius * 1.5f), 6, 11);
            for (int i = 0; i < n; i++)
            {
                float a = (i + Random.Range(-0.3f, 0.3f)) / n * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var go = new GameObject("Bubble bit");
                go.transform.SetParent(transform, false);
                go.transform.position = at + dir * radius * Random.Range(0.3f, 0.85f) + Vector3.up * 0.2f;
                float s = Mathf.Clamp(radius * Random.Range(0.3f, 0.5f), 0.55f, 1.6f);
                var card = FoodSpawner.Card(go.transform, bitMat != null ? bitMat : bubbleMat, s, Random.value * 20f);
                var bit = go.AddComponent<BubbleBit>();
                bit.Init(card, s, dir * Random.Range(1.5f, 3.5f) * Mathf.Max(1f, radius * 0.4f), Random.Range(0.35f, 0.9f));
                bits.Add(bit);
            }
        }

        void Update()
        {
            if (game == null || game.mode != CellStageGame.Mode.Swimming) return;
            Resolve(Time.deltaTime);
            // Popped bubbles come back somewhere else after a while.
            for (int i = refillAt.Count - 1; i >= 0; i--)
            {
                if (Time.time < refillAt[i]) continue;
                refillAt.RemoveAt(i);
                var old = obstacles.Find(o => o.popped);
                if (old != null)
                {
                    obstacles.Remove(old);
                    CellAssets.Kill(old.gameObject);
                }
                Place(ObstacleKind.Bubble);
            }
        }

        /// Pops bubbles hit by spikes, keeps bodies and food out of bubbles, and slows anything inside a snowflake.
        public void Resolve(float dt)
        {
            var player = game.player;
            if (player != null)
            {
                PopWithSpikes(player.body);
                float r = player.body.Radius * player.transform.localScale.x * 0.8f;
                var v = player.Velocity;
                if (Collide(player.transform, r, ref v, out var pn, out bool fixedHit))
                {
                    player.Velocity = v;
                    // Only a bubble stops a click-to-swim; a stone or shell is shoved along instead.
                    if (fixedHit) player.BumpWall(pn);
                }
                if (InSnow(player.transform.position, r)) player.Drag(SnowDrag, dt);
            }
            if (game.creatures != null)
                foreach (var c in game.creatures.creatures)
                {
                    if (c == null) continue;
                    PopWithSpikes(c.body);
                    float r = c.body.Radius * c.Scale * 0.8f;
                    Collide(c.transform, r, ref c.velocity, out _, out _);
                    if (InSnow(c.transform.position, r)) c.velocity *= Mathf.Exp(-SnowDrag * dt);
                }
            Slide(dt);
            if (game.food != null)
                foreach (var f in game.food.items)
                    if (f.gameObject.activeSelf && !f.eaten) PushOut(f.transform, f.Radius, out _);
        }
    }
}

using System.Collections.Generic;
using Spork.Cell;
using Spork.Gameplay;
using Spork.FishStage;
using UnityEngine;

namespace Spork.CreatureStage
{
    /// A meteor shower: first shooting stars high up, then rocks that fall round the creature. A glowing circle shows where each
    /// one will land, and closes as it comes. Some of them bring a star shard, worth DNA to whoever picks it up.
    public class StarFall
    {
        class Rock
        {
            public Vector3 at, way, from;
            public float age, lead, size, speed;
            public bool star, down, brings;
            public Transform body, trail, cap, mark, shard;
            public MeshRenderer look;
        }

        /// Only shooting stars for this long; then this many rocks, one every so often; each is announced this long before it lands.
        public const float Before = 5.5f, Every = 1.45f, Lead = 2.7f;
        public const int Rocks = 18, Shards = 5;
        /// How far from the middle of the circle it still hits you, and how hard (it never beats the creature).
        public const float Circle = 3f, Harm = 0.22f, Scares = 15f;
        public const int ShardDna = 8;
        /// How close you must come to a shard, and how long they lie there.
        public const float Reach = 1.4f, Lasts = 80f;
        const float Radius = 0.62f, Speed = 72f;

        readonly LandEvents events;
        readonly List<Rock> rocks = new List<Rock>();
        Material fire, cap;
        static readonly int HeatId = Shader.PropertyToID("_Heat"), PartId = Shader.PropertyToID("_Part");
        MaterialPropertyBlock own;
        Vector3 way;
        float clock, nextRock, nextStar, ended, flash;
        Vector3 flashAt;
        int fallen, brought;

        public int found, hits;
        public bool Falling { get; private set; }
        public int Landed { get; private set; }
        /// How many rocks have been sent, and where the next to land will (for the checks).
        public int Sent => fallen;
        public IEnumerable<Vector3> Marks { get { foreach (var r in rocks) if (!r.star && !r.down) yield return r.at; } }
        public IEnumerable<Vector3> ShardSpots { get { foreach (var r in rocks) if (r.shard != null) yield return r.at; } }
        public int ShardsLeft { get { int n = 0; foreach (var r in rocks) if (r.shard != null) n++; return n; } }

        public StarFall(LandEvents e) => events = e;

        public void Begin()
        {
            Clear();
            var game = events.game;
            if (fire == null)
            {
                fire = new Material(Sea.Look("Fire")) { name = "star trail", hideFlags = HideFlags.DontSave };
                fire.SetColor("_BaseColor", new Color(2.4f, 0.55f, 0.12f, 1f));
                fire.SetFloat("_Smoke", 0.5f);
                cap = new Material(fire) { name = "star glow", hideFlags = HideFlags.DontSave };
                cap.SetFloat("_Head", 1f);
                cap.SetVector("_Dir", new Vector4(0f, 1f, 0f, 0f));
                own = new MaterialPropertyBlock();
            }
            // They all come from the same side of the sky: from ahead, so that you see them come.
            float a = game.cam.yaw + 180f + events.R(-50f, 50f);
            way = (Quaternion.Euler(0f, a, 0f) * Vector3.forward * 0.8f + Vector3.down * 0.72f).normalized;
            clock = ended = flash = 0f;
            nextRock = Before;
            nextStar = 0.2f;
            fallen = brought = found = hits = Landed = 0;
            Falling = true;
            game.hud.Toast("Shooting stars! Rocks will fall from the sky: keep out of the glowing circles.", 9f, true);
        }

        public string Goal => Falling ? "Keep out of the glowing circles!" : "Pick up the star shards  (" + found + " of " + brought + ")";

        public Vector3? Where
        {
            get
            {
                if (Falling) return null;
                var p = events.game.player.transform.position;
                Vector3? best = null;
                foreach (var at in ShardSpots) if (!best.HasValue || (at - p).sqrMagnitude < (best.Value - p).sqrMagnitude) best = at;
                return best;
            }
        }

        /// One moment of it. False: it is over.
        public bool Step(float dt)
        {
            clock += dt;
            var game = events.game;
            var p = game.player.transform.position;
            fire.SetFloat("_Clock", clock);
            cap.SetFloat("_Clock", clock);
            if (Falling)
            {
                nextStar -= dt;
                if (nextStar <= 0f) { nextStar = events.R(0.35f, 1.1f); Streak(); }
                if (fallen < Rocks && clock >= nextRock)
                {
                    nextRock = clock + Every * events.R(0.7f, 1.3f);
                    Send(p);
                }
                if (fallen >= Rocks && !rocks.Exists(r => !r.star && !r.down))
                {
                    Falling = false;
                    if (brought > 0) game.hud.Toast("It's over. " + brought + " of the rocks brought a star shard: pick them up for DNA!", 7f);
                }
            }
            for (int i = rocks.Count - 1; i >= 0; i--)
            {
                var r = rocks[i];
                r.age += dt;
                if (r.star) { if (!Fly(r)) { Kill(r); rocks.RemoveAt(i); } }
                else if (!r.down) Fall(r, dt);
                else Lie(r, dt, p);
            }
            if (flash > 0f) { flash -= dt * 1.6f; events.Shine(flashAt + Vector3.up * 2f, 26f, 2.6f * Mathf.Max(0f, flash)); }
            if (Falling) return true;
            ended += dt;
            if (ShardsLeft == 0)
            {
                if (brought > 0 && found == brought) game.hud.Toast("You found every star shard!", 5f);
                return false;
            }
            if (ended < Lasts) return true;
            foreach (var r in rocks) if (r.shard != null) { CellAssets.Kill(r.shard.gameObject); r.shard = null; }
            game.hud.Toast("The star shards have gone dark.", 4f);
            return false;
        }

        // ---------- Up in the sky ----------

        /// A shooting star, far off: it only passes by.
        void Streak()
        {
            var cam = events.game.cam;
            var side = Quaternion.Euler(0f, cam.yaw + events.R(-60f, 60f), 0f) * Vector3.forward;
            var from = cam.Cam.transform.position + side * events.R(100f, 180f) + Vector3.up * events.R(34f, 80f);
            var r = new Rock { star = true, from = from, way = (way + Vector3.up * 0.42f).normalized, lead = events.R(0.9f, 1.6f), speed = 70f, size = events.R(0.35f, 0.75f) };
            Dress(r);
            rocks.Add(r);
        }

        bool Fly(Rock r)
        {
            float k = r.age / r.lead;
            if (k >= 1f) return false;
            Place(r, r.from + r.way * (r.speed * r.age), Mathf.Sin(k * Mathf.PI));
            return true;
        }

        void Dress(Rock r)
        {
            r.trail = events.Piece("star trail", FoodSpawner.Quad, fire);
            r.cap = events.Piece("star glow", FoodSpawner.Quad, cap);
            if (r.star) return;
            int which = fallen % 4;
            r.body = events.Piece("star rock", MeshKit.CachedMesh("starRock" + which, () => Island.Lump(20, 13, Shape(which))), Sea.Look("LandEmber"));
            r.look = r.body.GetComponent<MeshRenderer>();
            r.body.localScale = Vector3.one * (Radius * r.size);
        }

        /// A lumpy stone, broken off flat on some sides.
        static System.Func<Vector3, float> Shape(int which)
        {
            var rnd = new System.Random(which * 17 + 3);
            var cuts = new Vector4[7];
            for (int i = 0; i < cuts.Length; i++)
            {
                var d = new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f).normalized;
                cuts[i] = new Vector4(d.x, d.y, d.z, 0.66f + 0.3f * (float)rnd.NextDouble());
            }
            return d =>
            {
                float far = 1.08f + 0.06f * Mathf.Sin(d.x * 5f + which) * Mathf.Cos(d.z * 6f + d.y * 4f);
                foreach (var c in cuts) { float to = d.x * c.x + d.y * c.y + d.z * c.z; if (to > 0.01f) far = Mathf.Min(far, c.w / to); }
                return far;
            };
        }

        /// The rock with its fire is here now (big: 1; smaller while a shooting star comes and goes).
        void Place(Rock r, Vector3 at, float big)
        {
            var eye = events.game.cam.Cam.transform.position;
            float s = Mathf.Max(0.001f, r.size * big), far = Vector3.Distance(eye, at);
            // (Far ones are drawn a little bigger, or they'd be a dot.)
            s *= 1f + far * 0.012f;
            float wide = 4.6f * s, length = 21f * s;
            var ahead = Vector3.ProjectOnPlane(at - eye, r.way);
            if (ahead.sqrMagnitude < 1e-4f) ahead = Vector3.ProjectOnPlane(Vector3.forward, r.way);
            r.trail.SetPositionAndRotation(at - r.way * (length * 0.5f - s * 0.9f), Quaternion.LookRotation(ahead, r.way));
            r.trail.localScale = new Vector3(wide, length, 1f);
            var to = (at - eye).normalized;
            var up = Vector3.ProjectOnPlane(r.way, to);
            r.cap.SetPositionAndRotation(at, Quaternion.LookRotation(to, up.sqrMagnitude > 1e-4f ? up : Vector3.up));
            r.cap.localScale = Vector3.one * (4.4f * s);
            if (r.body != null)
            {
                r.body.position = at;
                r.body.rotation = Quaternion.Euler(r.age * 210f, r.age * 130f, 0f);
            }
        }

        // ---------- The rocks that land ----------

        /// The next rock: some come down where the creature is heading, others round about; those with a shard where it can walk.
        void Send(Vector3 p)
        {
            int n = fallen++;
            bool brings = brought + rocks.FindAll(r => r.brings && !r.down).Count < Shards && n % 3 == 1;
            Vector3 at;
            var v = events.game.player.velocity; v.y = 0f;
            if (n % 3 == 0) { if (!events.Spot(p + v * Lead * 0.8f, 0f, 3.5f, out at)) return; }
            else if (!events.Spot(p, brings ? 9f : 7f, brings ? 24f : 34f, out at)) return;
            var r = new Rock { at = at, way = way, lead = Lead, speed = Speed, size = events.R(0.85f, 1.25f), brings = brings };
            Dress(r);
            r.mark = events.Piece("landing mark", Disc, Sea.Look("LandMark"));
            r.mark.position = at;
            r.mark.localScale = Vector3.one * Circle;
            rocks.Add(r);
        }

        static Mesh Disc => MeshKit.CachedMesh("landDisc", () =>
        {
            const int around = 40, rings = 8;
            var v = new List<Vector3> { Vector3.zero };
            var t = new List<int>();
            for (int j = 1; j <= rings; j++)
                for (int i = 0; i < around; i++)
                {
                    float a = i * Mathf.PI * 2f / around;
                    v.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (j / (float)rings));
                    int At(int ring, int k) => ring == 0 ? 0 : 1 + (ring - 1) * around + k % around;
                    t.AddRange(new[] { At(j - 1, i), At(j, i + 1), At(j, i) });
                    if (j > 1) t.AddRange(new[] { At(j - 1, i), At(j - 1, i + 1), At(j, i + 1) });
                }
            var m = new Mesh();
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            // (The shader lays it on the land, which may be higher or lower.)
            m.bounds = new Bounds(Vector3.zero, new Vector3(2f, 4f, 2f));
            return m;
        });

        void Fall(Rock r, float dt)
        {
            float left = r.lead - r.age;
            events.game.look.Tread(r.at, Circle * 0.9f);
            own.Clear();
            own.SetFloat(PartId, Mathf.Clamp01(r.age / r.lead));
            r.mark.GetComponent<MeshRenderer>().SetPropertyBlock(own);
            if (left > 0f) { Place(r, r.at - r.way * (r.speed * left), 1f); return; }
            Land(r);
        }

        void Land(Rock r)
        {
            var game = events.game;
            var look = game.look;
            r.down = true;
            r.age = 0f;
            Landed++;
            CellAssets.Kill(r.trail.gameObject);
            CellAssets.Kill(r.cap.gameObject);
            CellAssets.Kill(r.mark.gameObject);
            r.trail = r.cap = r.mark = null;
            r.body.position = r.at + Vector3.up * (Radius * r.size * 0.25f);
            look.Scorch(r.at, 2.5f * r.size);
            // Earth and dust thrown up all round, sparks, and a flash.
            var earth = Color.Lerp(Island.GroundColor(r.at.x, r.at.z), new Color(0.3f, 0.2f, 0.16f), 0.6f);
            earth.a = 0.85f;
            var puffs = look.puffs;
            puffs.Burst(r.at, 0.8f, 11, 5.5f, 1.5f, 1.1f, earth);
            for (int i = 0; i < 9; i++)
            {
                float a = puffs.R(0f, 6.28f), s = puffs.R(3f, 7f);
                puffs.Add(r.at + Vector3.up * 0.4f, new Vector3(Mathf.Cos(a) * s, puffs.R(5f, 9f), Mathf.Sin(a) * s), puffs.R(0.7f, 1.2f), 0.1f, 0.05f, new Color(1f, 0.55f, 0.15f, 1f), 13f, 1f);
            }
            puffs.Add(r.at + Vector3.up * 0.8f, Vector3.up, 0.28f, 1.2f, 4.2f, new Color(1f, 0.72f, 0.35f, 0.9f), 0f, 1f);
            for (int i = 0; i < 3; i++) puffs.Add(r.at + Vector3.up * (0.6f + i * 0.5f), Vector3.up * puffs.R(1.4f, 2.4f) + LandLook.Wind * 0.8f, puffs.R(2.2f, 3.4f), 0.7f, 2.3f, new Color(0.32f, 0.28f, 0.32f, 0.5f));
            flash = 1f;
            flashAt = r.at;
            float d = Vector3.Distance(game.player.transform.position, r.at);
            game.cam.Shake(1.5f * Mathf.InverseLerp(34f, 3f, d));
            events.Boom(r.at);
            game.wild.Scare(r.at, Scares);
            var off = game.player.transform.position - r.at;
            float high = off.y; off.y = 0f;
            if (off.magnitude < Circle * 0.95f && high < 3f)
            {
                hits++;
                if (events.Hurt(Harm)) game.hud.Toast("A rock hit you! Watch for the glowing circles.", 4f, true);
                game.player.velocity += (off.sqrMagnitude > 0.01f ? off.normalized : Vector3.back) * 7f;
            }
            if (!r.brings) return;
            brought++;
            r.shard = FishQuests.MakeShard(events.transform, game.glowMaterial);
            r.shard.position = r.at + Vector3.up;
        }

        /// It lies there and cools; whoever comes close picks up its shard.
        void Lie(Rock r, float dt, Vector3 p)
        {
            own.Clear();
            own.SetFloat(HeatId, Mathf.Exp(-r.age / 11f));
            r.look.SetPropertyBlock(own);
            if (r.age < 9f && events.dice.NextDouble() < dt * 1.6f)
                events.game.look.puffs.Add(r.at + Vector3.up * 0.5f, Vector3.up * 1.2f + LandLook.Wind * 0.5f, 2.2f, 0.25f, 0.9f, new Color(0.4f, 0.36f, 0.4f, 0.35f));
            if (r.shard == null) return;
            float up = Mathf.Clamp01(r.age * 1.5f);
            r.shard.position = r.at + Vector3.up * (0.4f + 0.95f * up + Mathf.Sin(clock * 1.7f + r.at.x) * 0.12f);
            r.shard.rotation = Quaternion.Euler(0f, clock * 60f, 12f) * Quaternion.Euler(-90f, 0f, 0f);
            r.shard.localScale = Vector3.one * up;
            var game = events.game;
            if (r.age < 0.6f || new Vector2(p.x - r.at.x, p.z - r.at.z).magnitude > Reach + game.player.Radius || Mathf.Abs(p.y - r.at.y) > 3f) return;
            CellAssets.Kill(r.shard.gameObject);
            r.shard = null;
            found++;
            game.GetDna(ShardDna, "star shard");
            game.sounds.Friend();
            for (int i = 0; i < 8; i++)
            {
                var d = new Vector3(events.game.look.puffs.R(-1f, 1f), events.game.look.puffs.R(0.3f, 1.6f), events.game.look.puffs.R(-1f, 1f));
                game.look.puffs.Add(r.at + Vector3.up * 1.1f, d * 1.8f, 0.8f, 0.12f, 0.04f, new Color(1f, 0.7f, 0.35f, 1f), 2f, 1f);
            }
        }

        // ---------- Afterwards ----------

        /// The burnt rocks lie about for a while after it is over; then they sink into the ground.
        public void Tidy(float dt)
        {
            for (int i = rocks.Count - 1; i >= 0; i--)
            {
                var r = rocks[i];
                r.age += dt;
                if (r.star) { Kill(r); rocks.RemoveAt(i); continue; }
                own.Clear();
                own.SetFloat(HeatId, Mathf.Exp(-r.age / 11f));
                r.look.SetPropertyBlock(own);
                if (r.age < LandLook.BurnStays) continue;
                r.body.position += Vector3.down * (0.25f * dt);
                if (r.age > LandLook.BurnStays + 5f) { Kill(r); rocks.RemoveAt(i); }
            }
        }

        static void Kill(Rock r)
        {
            foreach (var t in new[] { r.body, r.trail, r.cap, r.mark, r.shard }) if (t != null) CellAssets.Kill(t.gameObject);
        }

        public void Clear()
        {
            foreach (var r in rocks) Kill(r);
            rocks.Clear();
            Falling = false;
        }
    }
}

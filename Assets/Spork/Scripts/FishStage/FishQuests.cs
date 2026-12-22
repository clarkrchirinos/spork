using System.Collections.Generic;
using Spork.Cell;
using Spork.Creature;
using Spork.Fish;
using UnityEngine;

namespace Spork.FishStage
{
    /// The three objectives between the intruder and the shore, which any fish can do whatever it eats:
    /// finding the lost young and leading them home, finding pearls all over the bay, and bringing a glowing shard of the
    /// rock that fell from the sky back to the cave with a hunter behind.
    public class FishQuests : MonoBehaviour
    {
        /// How close the fish has to come (beyond its own size) for a young one to follow, a pearl to be taken, and the shard.
        public const float YoungReach = 3f, PearlReach = 1.3f, ShardReach = 2.5f;
        /// The young ones: how big they are next to the player, how far behind the first follows, and how far away the
        /// player can get before one loses it and waits.
        public const float YoungSize = 0.38f, FollowGap = 1.6f, LoseDistance = 34f;
        /// How far apart the things to find are, at least, and how far from the cave.
        public const float Apart = 32f, FromCave = 30f;
        public const int PearlDna = 5;
        /// How far away the hunter is when the shard is taken.
        public const float HunterAway = 36f;

        public class Young
        {
            public Transform t;
            public FishBody body;
            public Vector3 spot, velocity;
            public bool following, home;
            public float clock;
        }

        public class Pearl
        {
            public Transform shell, pearl;
            public Vector3 at;
            public bool found;
        }

        public readonly List<Young> young = new List<Young>();
        public readonly List<Pearl> pearls = new List<Pearl>();
        /// The fallen rock, and its shard (at the rock, in the fish's mouth, or resting at home).
        public Transform star, shard;
        public Vector3 shardSpot;

        FishStageGame game;
        float clock;

        Objectives Goals => game.objectives;

        public void Init(FishStageGame g) => game = g;

        // ---------- Starting and finishing ----------

        /// Sets out what an objective needs. Whatever the one before left to find is cleared away.
        public void Begin(Goal goal)
        {
            foreach (var y in young) if (!y.home) CellAssets.Kill(y.t.gameObject);
            young.RemoveAll(y => !y.home);
            if (goal != Goal.Pearls) ClearPearls();
            if (goal != Goal.Star)
            {
                Goals.carrying = false;
                // The shard brought home still lights the cave after a save.
                if (goal > Goal.Star && shard == null) shard = MakeShard();
                ClearStar(goal > Goal.Star);
            }
            // The young ones already home still live in the cave after a save.
            if (goal >= Goal.Young)
                for (int i = young.Count; i < (goal == Goal.Young ? Goals.youngHome : Objectives.YoungNeeded); i++)
                    young.Add(MakeYoung(game.bay.caveCentre + Vector3.down, true));
            if (goal == Goal.Young)
            {
                var spots = Spots(Objectives.YoungNeeded, 21, 2.5f);
                for (int i = young.Count; i < Objectives.YoungNeeded; i++) young.Add(MakeYoung(spots[i], false));
            }
            if (goal == Goal.Pearls)
            {
                var spots = Spots(Objectives.PearlsNeeded, 47, 0.35f);
                for (int i = 0; i < spots.Count; i++) pearls.Add(MakePearl(spots[i], (Goals.pearls & (1 << i)) != 0, i));
            }
            if (goal == Goal.Star) MakeStar();
        }

        /// Clears everything away (a new fish starting over).
        public void Clear()
        {
            foreach (var y in young) CellAssets.Kill(y.t.gameObject);
            young.Clear();
            ClearPearls();
            ClearStar(false);
        }

        void ClearPearls()
        {
            foreach (var p in pearls) if (p.shell != null) CellAssets.Kill(p.shell.gameObject);
            pearls.Clear();
        }

        void ClearStar(bool keepShard)
        {
            if (star != null) CellAssets.Kill(star.gameObject);
            star = null;
            if (shard == null) return;
            if (keepShard) RestShard();
            else { CellAssets.Kill(shard.gameObject); shard = null; }
        }

        /// The shard lies at the back of the cave, lighting it up.
        void RestShard()
        {
            var back = game.bay.caveCentre - game.bay.caveOpening * (Bay.CaveInner - 1.6f);
            shard.position = new Vector3(back.x, Bay.SeabedY(back.x, back.z) + 0.45f, back.z);
            shard.rotation = Quaternion.Euler(-78f, 30f, 0f);
        }

        /// Places all over the bay, this high above the seabed: in water deep enough, clear of rocks, far from each other
        /// and from the cave. The same places every time.
        public List<Vector3> Spots(int count, int seed, float above)
        {
            var rnd = new System.Random(seed);
            var spots = new List<Vector3>();
            for (int tries = 0; spots.Count < count && tries < 6000; tries++)
            {
                float x = ((float)rnd.NextDouble() * 2f - 1f) * (Bay.HalfWidth - 18f);
                float z = Mathf.Lerp(Bay.DeepZ + 18f, Bay.ShoreZ - 34f, (float)rnd.NextDouble());
                // The more places have been turned down, the closer together they may be.
                float room = Mathf.Lerp(1f, 0.4f, tries / 5000f);
                if (Bay.DepthAt(x, z) < 5f) continue;
                if ((new Vector2(x, z) - Bay.CaveSpot).magnitude < FromCave) continue;
                var p = new Vector3(x, Bay.SeabedY(x, z) + above, z);
                if (game.bay.Blocked(p + Vector3.up * 2f, 2.2f)) continue;
                if (spots.Exists(s => (s - p).magnitude < Apart * room)) continue;
                spots.Add(p);
            }
            return spots;
        }

        // ---------- The young ones ----------

        Young MakeYoung(Vector3 at, bool home)
        {
            var go = new GameObject("Young one");
            go.transform.SetParent(transform, false);
            var y = new Young { t = go.transform, body = go.AddComponent<FishBody>(), home = home, spot = at, clock = young.Count * 1.7f };
            y.body.Build(game.player.design.Clone());
            y.t.localScale = Vector3.one * YoungSize * game.player.size;
            y.t.position = game.bay.Constrain(at, Size(y));
            return y;
        }

        static float Size(Young y) => y.body.Radius * y.t.localScale.x * 0.8f;

        /// The young ones look like the player: they change along with it.
        public void Redress()
        {
            foreach (var y in young) y.body.Build(game.player.design.Clone());
        }

        float playerSpeed;
        Vector3 lastPlayer;

        void StepYoung(float dt)
        {
            var player = game.player;
            var bay = game.bay;
            var pp = player.transform.position;
            // How fast the player is really getting along (being carried or pushed counts too).
            playerSpeed = Mathf.Lerp(playerSpeed, Mathf.Min(25f, (pp - lastPlayer).magnitude / Mathf.Max(1e-4f, dt)), 1f - Mathf.Exp(-6f * dt));
            lastPlayer = pp;
            bool playerHome = bay.InCave(pp);
            int line = 0;
            foreach (var y in young)
            {
                y.clock += dt;
                var me = y.t.position;
                Vector3 to;
                float top = 1.6f;
                if (y.home)
                {
                    // At home: swimming slowly round and round the cave.
                    float a = y.clock * 0.35f + young.IndexOf(y) * Mathf.PI * 2f / Objectives.YoungNeeded;
                    to = bay.caveCentre + new Vector3(Mathf.Sin(a) * 2.6f, -1.2f + Mathf.Sin(a * 1.7f) * 0.5f, Mathf.Cos(a) * 2.6f) - me;
                }
                else if (!y.following)
                {
                    // Lost: turning in small, unsure circles.
                    float a = y.clock * 0.6f;
                    to = y.spot + new Vector3(Mathf.Sin(a) * 1.4f, Mathf.Sin(a * 1.3f) * 0.4f, Mathf.Cos(a) * 1.4f) - me;
                    if (Goals.current == Goal.Young && (pp - me).magnitude < player.Radius + Size(y) + YoungReach)
                    {
                        y.following = true;
                        game.hud.Toast(young.Exists(o => !o.home && !o.following)
                            ? "It's one of your own young! It follows you now. Find the others, or lead it home."
                            : "That's all of them! Lead them home to your cave.", 5f);
                    }
                }
                else if (playerHome)
                {
                    // Home is close: round to the cave's mouth and in through it.
                    var fromCentre = me - bay.caveCentre;
                    bool atMouth = Vector3.Angle(fromCentre, bay.caveOpening) < 14f;
                    to = (atMouth ? bay.caveCentre : bay.caveCentre + bay.caveOpening * (Bay.CaveOuter + 2.5f)) - me;
                    // (Not through the walls: on the far side it goes round.)
                    if (!atMouth && Vector3.Dot(fromCentre, bay.caveOpening) < 0f)
                    {
                        var side = Vector3.ProjectOnPlane(fromCentre, bay.caveOpening);
                        to = bay.caveCentre + (side.sqrMagnitude > 0.1f ? side.normalized : Vector3.up) * (Bay.CaveOuter + 3f) + bay.caveOpening * 3f - me;
                    }
                    top = 7f;
                }
                else
                {
                    // In a line behind the player, keeping up even when it sprints.
                    to = pp - player.transform.forward * (player.Radius + FollowGap * (1 + line)) + player.transform.right * (line % 2 == 0 ? 0.6f : -0.6f) - me;
                    line++;
                    top = Mathf.Max(4f, playerSpeed * 1.3f + 1f);
                    if ((pp - me).magnitude > LoseDistance)
                    {
                        y.following = false;
                        y.spot = me;
                    }
                }
                var want = Vector3.ClampMagnitude(to * 1.6f, top);
                y.velocity = Vector3.Lerp(y.velocity, want, 1f - Mathf.Exp(-4f * dt));
                y.t.position = bay.Constrain(me + y.velocity * dt, Size(y));
                if (y.velocity.sqrMagnitude > 0.04f)
                    y.t.rotation = Quaternion.Slerp(y.t.rotation, Quaternion.LookRotation(y.velocity), 1f - Mathf.Exp(-5f * dt));
                y.body.swim = Mathf.Clamp01(0.25f + y.velocity.magnitude / 5f);
                y.body.Tick(dt);
                y.body.Animate(y.clock);
                if (y.following && !y.home && bay.InCave(y.t.position))
                {
                    y.home = true;
                    y.following = false;
                    Goals.youngHome++;
                    game.hud.Pop("Home safe!");
                    game.hud.SetObjective(Goals.Text);
                }
            }
            if (Goals.current == Goal.Young && Goals.youngHome >= Objectives.YoungNeeded) game.CompleteObjective();
        }

        // ---------- The pearls ----------

        static Mesh ShellMesh => Sculpt.Cached("pearlShell", s =>
            s.Ball(Vector3.zero, new Vector3(0.62f, 0.13f, 0.5f), d =>
            {
                // Ribs fanning out from the hinge at the back.
                float rib = Mathf.Sin(Mathf.Atan2(d.x, d.z + 1.15f) * 26f) * 0.5f + 0.5f;
                return Sculpt.Ink.Paint(Color.Lerp(new Color(0.78f, 0.42f, 0.55f), new Color(0.98f, 0.8f, 0.78f), rib), 0.5f);
            }, 30, 9));

        Pearl MakePearl(Vector3 at, bool found, int i)
        {
            var root = new GameObject("Pearl shell").transform;
            root.SetParent(transform, false);
            root.position = new Vector3(at.x, Bay.SeabedY(at.x, at.z) + 0.1f, at.z);
            root.rotation = Quaternion.FromToRotation(Vector3.up, Bay.SeabedNormal(at.x, at.z)) * Quaternion.Euler(0f, i * 77f, 0f);
            root.localScale = Vector3.one * 1.5f;
            Piece(root, "lower", ShellMesh, Sea.Skin, Vector3.zero, Quaternion.identity, Vector3.one);
            Piece(root, "upper", ShellMesh, Sea.Skin, new Vector3(0f, 0.5f, -0.76f), Quaternion.Euler(-125f, 0f, 0f), Vector3.one);
            var p = new Pearl { shell = root, at = root.position + root.up * 0.45f, found = found };
            if (!found)
            {
                p.pearl = Piece(root, "pearl", Sculpt.Cached("pearl", s => s.Ball(Vector3.zero, 0.27f, Sculpt.Ink.Paint(Color.white), 18, 12)), game.glowMaterial, new Vector3(0f, 0.36f, 0f), Quaternion.identity, Vector3.one);
                CellAssets.Tint(p.pearl.GetComponent<Renderer>(), new Color(0.8f, 0.95f, 1.1f));
            }
            return p;
        }

        static Transform Piece(Transform parent, string name, Mesh mesh, Material mat, Vector3 at, Quaternion turn, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = turn;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        void StepPearls()
        {
            var player = game.player;
            for (int i = 0; i < pearls.Count; i++)
            {
                var p = pearls[i];
                if (p.found) continue;
                p.pearl.localScale = Vector3.one * (1f + Mathf.Sin(clock * 2.4f + i) * 0.1f);
                float gap = Mathf.Min((player.transform.position - p.at).magnitude - player.Radius, (player.body.MouthPoint - p.at).magnitude);
                if (gap > PearlReach) continue;
                p.found = true;
                CellAssets.Kill(p.pearl.gameObject);
                p.pearl = null;
                Goals.pearls |= 1 << i;
                game.Gain(PearlDna);
                game.hud.SetObjective(Goals.Text);
                if (Goals.PearlsFound >= Objectives.PearlsNeeded) { game.CompleteObjective(); return; }
            }
        }

        // ---------- The rock that fell from the sky ----------

        static readonly Color Ember = new Color(1.9f, 0.75f, 0.22f);

        /// Where the rock lies: the deep end of the bay, clear of the other rocks.
        Vector3 StarSpot()
        {
            var rnd = new System.Random(8);
            var best = new Vector2(20f, Bay.DeepZ + 24f);
            for (int i = 0; i < 300; i++)
            {
                var p = new Vector2(((float)rnd.NextDouble() * 2f - 1f) * 45f, Bay.DeepZ + 20f + (float)rnd.NextDouble() * 14f);
                if (game.bay.Blocked(new Vector3(p.x, Bay.SeabedY(p.x, p.y) + 5f, p.y), 5f)) continue;
                best = p;
                break;
            }
            return new Vector3(best.x, Bay.SeabedY(best.x, best.y), best.y);
        }

        void MakeStar()
        {
            var at = StarSpot();
            star = new GameObject("Fallen rock").transform;
            star.SetParent(transform, false);
            star.position = at;
            var size = new Vector3(2.6f, 2f, 2.3f);
            var rock = Piece(star, "rock", Bay.RockWithUv(77, size), game.rockMaterial, Vector3.up * 0.7f, Quaternion.Euler(12f, 40f, -16f), size);
            CellAssets.Tint(rock.GetComponent<Renderer>(), new Color(0.3f, 0.24f, 0.28f));
            // Embers still glowing in its cracks, and bits of it lying about.
            var rnd = new System.Random(4);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var mesh = Bay.RockMesh(77);
            var verts = mesh.vertices;
            var faces = mesh.triangles;
            var ember = Sculpt.Cached("ember", s => s.Ball(Vector3.zero, 1f, Sculpt.Ink.Paint(Color.white), 12, 8));
            for (int i = 0; i < 70; i++)
            {
                // Each glowing crack runs along an edge between two of the rock's flat faces.
                int f = rnd.Next(faces.Length / 3) * 3, side = rnd.Next(3);
                Vector3 a = rock.TransformPoint(verts[faces[f + side]]), b = rock.TransformPoint(verts[faces[f + (side + 1) % 3]]);
                if (Mathf.Min(a.y, b.y) < at.y + 0.2f || (b - a).magnitude < 0.25f) continue;
                float thick = R(0.03f, 0.055f);
                var e = Piece(star, "ember", ember, game.glowMaterial, (a + b) * 0.5f - at, Quaternion.LookRotation(b - a), new Vector3(thick, thick, (b - a).magnitude * 0.55f));
                CellAssets.Tint(e.GetComponent<Renderer>(), Ember * R(0.7f, 1f));
            }
            for (int i = 0; i < 7; i++)
            {
                float a = i * 0.9f + R(-0.3f, 0.3f), far = R(3.2f, 5f), s = R(0.25f, 0.6f);
                var p = at + new Vector3(Mathf.Sin(a) * far, 0f, Mathf.Cos(a) * far);
                p.y = Bay.SeabedY(p.x, p.z) + s * 0.2f;
                var bit = Piece(star, "bit", Bay.RockWithUv(80 + i, Vector3.one * s), game.rockMaterial, p - at, Quaternion.Euler(R(0f, 360f), R(0f, 360f), 0f), Vector3.one * s);
                CellAssets.Tint(bit.GetComponent<Renderer>(), new Color(0.3f, 0.24f, 0.28f));
            }
            shardSpot = at + Vector3.up * 3.3f;
            if (shard != null) CellAssets.Kill(shard.gameObject);
            shard = MakeShard();
            shard.position = shardSpot;
            Goals.carrying = false;
        }

        /// A splinter of the rock, all aglow: a six-sided crystal pointed at both ends.
        Transform MakeShard()
        {
            // Its faces glow in three shades, so it looks cut and not flat.
            var shades = new[] { new Color(2f, 1.25f, 0.6f), new Color(1.7f, 0.62f, 0.22f), new Color(1.05f, 0.26f, 0.2f) };
            var rings = new[] { new Vector2(-0.45f, 0f), new Vector2(-0.16f, 0.17f), new Vector2(0.12f, 0.15f), new Vector2(0.5f, 0f) };
            var t = new GameObject("Glowing shard").transform;
            t.SetParent(transform, false);
            for (int shade = 0; shade < shades.Length; shade++)
            {
                var b = new MeshKit.Builder();
                for (int ring = 0; ring < 3; ring++)
                    for (int x = 0; x < 6; x++)
                    {
                        if ((x + ring) % 3 != shade) continue;
                        Vector3 P(int r, int k) { float a = k * Mathf.PI / 3f; return new Vector3(Mathf.Cos(a) * rings[r].y, Mathf.Sin(a) * rings[r].y, rings[r].x); }
                        if (rings[ring].y > 0f) b.TriOut(P(ring, x), P(ring, x + 1), P(ring + 1, x), Vector3.zero);
                        if (rings[ring + 1].y > 0f) b.TriOut(P(ring, x + 1), P(ring + 1, x + 1), P(ring + 1, x), Vector3.zero);
                    }
                var side = Piece(t, "face", b.Build("skyShard" + shade), game.glowMaterial, Vector3.zero, Quaternion.identity, Vector3.one * 1.3f);
                CellAssets.Tint(side.GetComponent<Renderer>(), shades[shade]);
            }
            return t;
        }

        void StepStar()
        {
            var player = game.player;
            if (shard == null) return;
            if (!Goals.carrying)
            {
                shard.position = shardSpot + Vector3.up * Mathf.Sin(clock * 1.4f) * 0.2f;
                shard.rotation = Quaternion.Euler(0f, clock * 50f, 14f) * Quaternion.Euler(-90f, 0f, 0f);
                if ((player.transform.position - shardSpot).magnitude > player.Radius + ShardReach) return;
                Goals.carrying = true;
                game.hud.SetObjective(Goals.Text);
                bool hunted = SendHunter() != null;
                game.hud.Toast(hunted ? "You have the glowing shard! But a hunter has seen its light. Get home to your cave: sprint with Shift!" : "You have the glowing shard! Take it home to your cave.", 7f);
            }
            // Held upright at the mouth (lying flat it looks like a beak).
            shard.position = player.body.MouthPoint + (player.transform.forward * 0.3f - player.transform.up * 0.08f) * player.size;
            shard.rotation = player.transform.rotation * Quaternion.Euler(-78f, 0f, 0f);
            if (!game.bay.InCave(player.transform.position)) return;
            RestShard();
            game.CompleteObjective();
        }

        /// The nearest wild predator comes after the player (from just out of sight, if it was far away). Null if there are none.
        FishCreature SendHunter()
        {
            FishCreature hunter = null;
            var pp = game.player.transform.position;
            float best = float.MaxValue;
            foreach (var c in game.creatures.all)
            {
                if (c == null || c.Kind != FishKind.Predator || c.role != FishCreature.Role.Wild) continue;
                float d = (c.transform.position - pp).magnitude;
                if (d < best) { best = d; hunter = c; }
            }
            if (hunter == null) return null;
            if (best > HunterAway)
                for (int i = 0; i < 24; i++)
                {
                    // Off to one side, so it isn't in the way home.
                    var home = game.bay.caveCentre - pp;
                    var dir = Quaternion.Euler(0f, 100f + i * 7f, 0f) * new Vector3(home.x, 0f, home.z).normalized;
                    var at = game.bay.Constrain(pp + dir * HunterAway + Vector3.up * 4f, hunter.Radius, false);
                    if ((at - pp).magnitude < HunterAway * 0.7f || game.bay.Blocked(at, hunter.Radius)) continue;
                    hunter.transform.position = at;
                    hunter.velocity = Vector3.zero;
                    break;
                }
            hunter.restUntil = hunter.lostUntil = hunter.fleeUntil = 0f;
            hunter.chaseUntil = hunter.clock + FishCreatures.ChaseTime * 2f;
            return hunter;
        }

        // ---------- Running ----------

        public void Step(float dt)
        {
            clock += dt;
            if (young.Count > 0) StepYoung(dt);
            if (Goals.current == Goal.Pearls) StepPearls();
            if (Goals.current == Goal.Star) StepStar();
        }

        /// The player was eaten: the young ones following wait where they are, and the shard drifts back to its rock.
        public void PlayerDied()
        {
            foreach (var y in young)
                if (y.following)
                {
                    y.following = false;
                    y.spot = y.t.position;
                }
            if (!Goals.carrying) return;
            Goals.carrying = false;
            if (shard != null) shard.position = shardSpot;
            game.hud.SetObjective(Goals.Text);
        }

        /// Where the arrow points for these objectives: the nearest one still to find, or home.
        public Vector3? Place()
        {
            var pp = game.player.transform.position;
            Vector3? best = null;
            float bestD = float.MaxValue;
            void Try(Vector3 p) { float d = (p - pp).sqrMagnitude; if (d < bestD) { bestD = d; best = p; } }
            var home = game.bay.caveCentre;
            switch (Goals.current)
            {
                case Goal.Young:
                    foreach (var y in young) if (!y.home && !y.following) Try(y.t.position);
                    return best ?? home;
                case Goal.Pearls:
                    foreach (var p in pearls) if (!p.found) Try(p.at);
                    return best;
                case Goal.Star: return Goals.carrying ? home : shardSpot;
                default: return null;
            }
        }
    }
}

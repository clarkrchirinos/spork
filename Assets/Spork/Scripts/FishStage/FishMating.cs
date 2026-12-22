using System.Collections.Generic;
using Spork.Cell;
using Spork.Fish;
using Spork.Gameplay;
using UnityEngine;

namespace Spork.FishStage
{
    /// Mating in the home cave (E): a fish like the player's swims in through the cave's opening with hearts spinning
    /// round its head. When it reaches the player it lays an egg and swims off, the camera moves in on the egg, and the
    /// fish editor opens. When the editor closes, the player's new fish hatches out of the egg. This is the only way back
    /// into the editor after the start of the stage.
    public class FishMating : MonoBehaviour
    {
        public enum Phase { None, Approach, Leaving, Hatching, GivingUp }

        /// How fast the mate swims in and away, and how long it keeps trying before it gives up.
        public const float ApproachSpeed = 3.2f, LeaveSpeed = 4.5f, GiveUpTime = 25f;
        /// After the egg: how long the camera takes to move in on it, when the screen starts washing pink, and when the
        /// editor opens.
        public const float ZoomTime = 2.6f, FadeFrom = 2.1f, EditorAt = 2.9f;
        /// How far from the egg the camera ends up.
        public const float EggView = 1.6f;
        /// Hearts round the mate's head: how many, how fast they spin (degrees a second) and how big they are.
        public const int Hearts = 5;
        public const float HeartSpin = 140f, HeartSize = 0.32f;
        public static readonly Color Wash = new Color(1f, 0.9f, 0.96f);
        /// The egg: a smooth shell in a random colour with a random design, this tall times the fish's size.
        public const float EggHeight = 0.5f;

        public Phase phase;
        public Transform mate, egg;
        public FishBody mateBody;
        public readonly List<Transform> hearts = new List<Transform>();
        /// Time in the current phase.
        public float clock;

        FishStageGame game;
        Material heartMat;
        Vector3 mateVelocity;
        float animClock;
        /// Where the mate swims through on its way: outside the cave's opening, just inside it, then to the player.
        readonly List<Vector3> path = new List<Vector3>();

        public bool Active => phase != Phase.None;

        public void Init(FishStageGame g)
        {
            game = g;
            if (g.bubbleMaterial != null)
            {
                heartMat = new Material(g.bubbleMaterial) { name = "Heart" };
                heartMat.SetTexture("_BaseMap", Courtship.HeartTexture());
                heartMat.SetFloat("_ShadeStrength", 0f);
                heartMat.SetFloat("_Glass", 0f);
                heartMat.SetFloat("_EdgeLight", 0f);
                heartMat.SetColor("_ShadowColor", Courtship.Shade);
                heartMat.SetFloat("_Highlight", 0f);
                heartMat.SetFloat("_RimDark", 0f);
            }
        }

        /// Why E can't call a mate right now (shown to the player), or null if it can.
        public string WhyNot()
        {
            if (Active) return "";
            if (!game.hasHome) return "Find a cave to call home first: mates only come to your home cave.";
            if (!game.bay.InCave(game.player.transform.position)) return "Swim into your cave, then press E to call a mate.";
            if (game.creatures.intruder != null && game.creatures.all.Contains(game.creatures.intruder) && !game.creatures.intruder.leaving)
                return "Chase the intruder out of your cave first!";
            return null;
        }

        /// The player pressed E. Returns whether a mate is now on its way.
        public bool Call()
        {
            var why = WhyNot();
            if (why != null)
            {
                if (why.Length > 0) game.hud.Toast(why);
                return false;
            }
            SpawnMate();
            if (game.sounds != null) game.sounds.MateCall();
            phase = Phase.Approach;
            clock = 0f;
            game.hud.Toast("A mate heard your call! It's swimming into your cave.");
            return true;
        }

        void SpawnMate()
        {
            var bay = game.bay;
            var player = game.player;
            var open = bay.caveOpening;
            path.Clear();
            path.Add(bay.caveCentre + open * (Bay.CaveOuter + 2f));
            path.Add(bay.caveCentre + open * (Bay.CaveInner - 2f));
            var start = bay.caveCentre + open * (Bay.CaveOuter + 12f);

            var go = new GameObject("Mate");
            go.transform.SetParent(transform, false);
            mate = go.transform;
            mateBody = go.AddComponent<FishBody>();
            mateBody.Build(game.player.design.Clone());
            mate.localScale = Vector3.one * player.size;
            mate.position = bay.Constrain(start, mateBody.Radius * player.size * 0.8f, false);
            mate.rotation = Quaternion.LookRotation(path[0] - mate.position);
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

        /// Just above the mate's head, in its own space.
        Vector3 Head => new Vector3(0f, mateBody != null ? mateBody.Radius * 0.9f + 0.25f : 0.6f, mateBody != null ? mateBody.HeadZ * 0.6f : 0.5f);

        void SpinHearts()
        {
            if (mate == null || mateBody == null) return;
            float ring = Mathf.Max(0.35f, mateBody.Radius * 0.6f);
            var cam = game.cam != null ? game.cam.Cam : null;
            for (int i = 0; i < hearts.Count; i++)
            {
                if (hearts[i] == null) continue;
                float a = (clock * HeartSpin + i * 360f / hearts.Count) * Mathf.Deg2Rad;
                hearts[i].localPosition = Head + new Vector3(Mathf.Cos(a) * ring, Mathf.Sin(clock * 3f + i) * 0.08f, Mathf.Sin(a) * ring);
                if (cam != null) hearts[i].rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, Mathf.Sin(clock * 4f + i * 1.3f) * 14f);
            }
        }

        /// One step, dt seconds long (the stage calls this every step).
        public void Step(float dt)
        {
            if (game == null || phase == Phase.None) return;
            switch (phase)
            {
                case Phase.Approach:
                    if (game.mode != FishStageGame.Mode.Swimming) return;
                    clock += dt;
                    Approach(dt);
                    break;
                case Phase.Leaving:
                    clock += dt;
                    Leave(dt);
                    break;
                case Phase.GivingUp:
                    clock += dt;
                    SwimAway(dt);
                    if (clock > 4f) { RemoveMate(); phase = Phase.None; }
                    break;
            }
            if (mateBody != null)
            {
                mateBody.Tick(dt);
                animClock += dt;
                mateBody.Animate(animClock);
            }
            SpinHearts();
        }

        /// How close the two fish are when they touch.
        public float TouchDistance => game.player.Radius + (mateBody != null ? mateBody.Radius * mate.localScale.x * 0.8f : 0.5f) + 0.25f;

        void Approach(float dt)
        {
            var player = game.player;
            // Past each point on the way in, on to the next; then straight to the player.
            while (path.Count > 0 && (path[0] - mate.position).magnitude < 1.2f) path.RemoveAt(0);
            var goal = path.Count > 0 ? path[0] : player.transform.position;
            if ((player.transform.position - mate.position).magnitude <= TouchDistance)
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
            Swim(goal - mate.position, ApproachSpeed, dt);
        }

        void Swim(Vector3 to, float speed, float dt)
        {
            var dir = to.sqrMagnitude > 1e-4f ? to.normalized : mate.forward;
            float s = mate.localScale.x;
            mateVelocity = Vector3.Lerp(mateVelocity, dir * speed * s, 1f - Mathf.Exp(-3f * dt));
            mate.position = game.bay.Constrain(mate.position + mateVelocity * dt, mateBody.Radius * s * 0.8f);
            if (mateVelocity.sqrMagnitude > 0.01f)
                mate.rotation = Quaternion.Slerp(mate.rotation, Quaternion.LookRotation(mateVelocity), 1f - Mathf.Exp(-4f * dt));
            mateBody.swim = Mathf.Clamp01(mateVelocity.magnitude / Mathf.Max(0.1f, speed * s));
        }

        void SwimAway(float dt)
        {
            if (mate == null) return;
            // Back out through the opening.
            var outside = game.bay.caveCentre + game.bay.caveOpening * (Bay.CaveOuter + 14f);
            Swim(outside - mate.position, LeaveSpeed, dt);
        }

        Vector3 camFrom;

        /// They touched: the mate lays an egg on the sand in front of the player and swims off; the camera moves in on it.
        void LayEgg()
        {
            var player = game.player;
            // On the sand just in front of the player, toward the mate, where it can be seen.
            var toward = mate.position - player.transform.position;
            toward.y = 0f;
            if (toward.sqrMagnitude < 1e-4f) toward = player.transform.forward;
            var at = player.transform.position + toward.normalized * (player.Radius + 0.45f * player.size);
            at.y = Bay.SeabedY(at.x, at.z) + EggHeight * player.size * 0.5f;
            egg = MakeEgg(at, player.size).transform;
            foreach (var h in hearts) if (h != null) CellAssets.Kill(h.gameObject);
            hearts.Clear();
            phase = Phase.Leaving;
            clock = 0f;
            game.mode = FishStageGame.Mode.Transition;
            game.hud.SetMunch(null);
            player.velocity = Vector3.zero;
            player.body.swim = 0f;
            game.cam.follow = false;
            camFrom = game.cam.Cam != null ? game.cam.Cam.transform.position : Vector3.zero;
        }

        /// The designs an egg can have: spots, wavy stripes, patches or neat rings (patterns of the creature skin).
        static readonly int[] EggDesigns = { 2, 3, 4, 6 };
        const int EggShells = 6;

        /// A smooth egg (thick end down), 1 tall. Each shell carries the design in another size and place.
        static Mesh EggShell(int shell) => MeshKit.CachedMesh("fishEgg" + shell, () =>
        {
            const int around = 40, up = 28;
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var skins = new List<Vector4>();
            var rests = new List<Vector4>();
            var tris = new List<int>();
            float scale = 1.7f + shell % 3 * 0.55f;
            var shift = new Vector3(shell * 3.1f, shell * 1.7f, shell * 5.3f);
            Vector3 At(float a, float b)
            {
                float y = Mathf.Cos(b);
                float wide = 0.37f * Mathf.Sin(b) * (1f - 0.16f * y);
                return new Vector3(Mathf.Cos(a) * wide, y * 0.5f, Mathf.Sin(a) * wide);
            }
            for (int j = 0; j <= up; j++)
                for (int i = 0; i <= around; i++)
                {
                    float a = i * Mathf.PI * 2f / around, b = j * Mathf.PI / up;
                    var p = At(a, b);
                    var n = j == 0 ? Vector3.up : j == up ? Vector3.down : Vector3.Cross((At(a, b + 0.01f) - At(a, b - 0.01f)) * 50f, (At(a + 0.1f, b) - At(a - 0.1f, b)) * 50f).normalized;
                    if (Vector3.Dot(n, p) < 0f) n = -n;
                    verts.Add(p);
                    normals.Add(n);
                    colors.Add(Color.white);
                    skins.Add(new Vector4(0f, 1f, 0f, 0.5f));
                    // The design runs round the egg: its rings and stripes lie across, from top to bottom.
                    rests.Add(new Vector4(p.x * scale + shift.x, p.z * scale + shift.y, p.y * scale + shift.z, 0.66f + (0.5f - p.y) * (0.5f + shell % 3 * 0.25f)));
                }
            for (int j = 0; j < up; j++)
                for (int i = 0; i < around; i++)
                {
                    int k = j * (around + 1) + i, m = k + around + 1;
                    tris.Add(k); tris.Add(k + 1); tris.Add(m);
                    tris.Add(k + 1); tris.Add(m + 1); tris.Add(m);
                }
            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, skins);
            mesh.SetUVs(1, rests);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        });

        Material eggSkin;

        /// A 3D egg: smooth all over, with its own colours and design each time.
        public GameObject MakeEgg(Vector3 at, float size)
        {
            var go = new GameObject("Egg");
            go.transform.SetParent(transform, false);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = EggShell(Random.Range(0, EggShells));
            // The second colour is well away from the first, and darker or paler, so the design always shows.
            float hue = Random.value;
            var shell = Color.HSVToRGB(hue, Random.Range(0.4f, 0.75f), Random.Range(0.85f, 1f));
            float other = Mathf.Repeat(hue + Random.Range(0.25f, 0.75f), 1f);
            var marks = Random.value < 0.6f ? Color.HSVToRGB(other, Random.Range(0.6f, 0.85f), Random.Range(0.4f, 0.6f)) : Color.HSVToRGB(other, Random.Range(0.08f, 0.2f), 1f);
            if (eggSkin != null) CellAssets.Kill(eggSkin);
            eggSkin = new Material(Sea.Skin) { name = "egg skin" };
            eggSkin.SetColor("_BaseColor", shell);
            eggSkin.SetColor("_AccentColor", marks);
            eggSkin.SetColor("_BellyColor", shell);
            eggSkin.SetFloat("_Pattern", EggDesigns[Random.Range(0, EggDesigns.Length)]);
            eggSkin.SetFloat("_Shine", 0.55f);
            go.AddComponent<MeshRenderer>().sharedMaterial = eggSkin;
            // The egg mesh is 1 tall: scale it to EggHeight times the fish's size.
            go.transform.localScale = Vector3.one * size * EggHeight;
            return go;
        }

        void Leave(float dt)
        {
            SwimAway(dt);
            var cam = game.cam.Cam;
            if (cam != null && egg != null)
            {
                float k = Mathf.Clamp01(clock / ZoomTime);
                k = k * k * (3f - 2f * k);
                var from = camFrom - egg.position;
                var close = egg.position + from.normalized * EggView * game.player.size + Vector3.up * 0.3f;
                cam.transform.position = Vector3.Lerp(camFrom, close, k);
                cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(egg.position - cam.transform.position), 1f - Mathf.Exp(-6f * dt));
            }
            game.hud.SetFade(Wash, Mathf.InverseLerp(FadeFrom, EditorAt, clock));
            if (clock < EditorAt) return;
            // Into the editor: the mate is gone and the egg waits for the new fish.
            RemoveMate();
            game.hud.SetFade(Wash, 0f);
            phase = Phase.Hatching;
            clock = 0f;
            game.OpenEditor(false);
        }

        /// The editor closed: the new fish hatches out of the egg.
        public void Hatch()
        {
            if (phase != Phase.Hatching) return;
            var player = game.player;
            if (egg != null)
            {
                player.transform.position = game.bay.ConstrainOwn(egg.position + Vector3.up * 0.6f, player.Radius);
                CellAssets.Kill(egg.gameObject);
            }
            egg = null;
            player.velocity = Vector3.zero;
            player.Heal();
            game.cam.Snap();
            phase = Phase.None;
            game.hud.Toast("Your new fish hatched from the egg!");
        }

        void RemoveMate()
        {
            if (mate != null) CellAssets.Kill(mate.gameObject);
            mate = null;
            mateBody = null;
            hearts.Clear();
        }

        /// Something else took over (the player died): everything is cleared away.
        public void Cancel()
        {
            RemoveMate();
            if (egg != null) CellAssets.Kill(egg.gameObject);
            egg = null;
            if (game != null && game.cam != null) game.cam.follow = true;
            if (game != null && game.hud != null) game.hud.SetFade(Wash, 0f);
            phase = Phase.None;
            clock = 0f;
        }
    }
}
